using System;
using System.Collections.Generic;
using Deckle.Inference.Onnx;

namespace Deckle.Vad;

// Silero VAD over ONNX Runtime (CPU). Wraps a long-lived OnnxModelSession, loaded
// once and reused across utterances. The recurrent state Silero threads
// window-to-window lives in a SileroStream: this class keeps one for the trim,
// which Reset() clears at the start of every detection so each buffer is
// independent, and OpenStream() gives another caller a stream of its own on the
// same session.
//
// Runs at 16 kHz over 512-sample windows, each fed with a 64-sample context prefix
// carried from the previous window (the reference OnnxWrapper behaviour).
//
// Inference (this class) and the decision logic (SileroSpeechTimestamps) are kept
// separate on purpose: the state machine is pure and unit-tested, this is the thin
// model-bound part that cannot be exercised without the model file.
public sealed class SileroVad : IDisposable
{
    private const int WindowSamples = SileroSpeechTimestamps.WindowSamples;  // 512

    private readonly OnnxModelSession _session;
    private readonly SileroStream _trimStream;

    public SileroVad(string modelPath)
    {
        _session = new OnnxModelSession(modelPath);
        _trimStream = new SileroStream(_session);
    }

    // A stream of its own on this model, for a caller that runs on another
    // thread than the trim: the live segmenter hears each frame on the capture
    // thread while the consumer trims utterances on its task. The session is
    // shared (ONNX Runtime runs one session from several threads); the state
    // and the buffers are not. The stream lives no longer than this instance.
    public SileroStream OpenStream() => new(_session);

    // Spans in sample indices of a 16 kHz mono buffer, padded per options. An
    // empty list means "no speech in this buffer".
    public IReadOnlyList<SpeechSegment> DetectSpeech(ReadOnlySpan<float> samples, SileroVadOptions options)
    {
        Reset();
        int windows = (samples.Length + WindowSamples - 1) / WindowSamples;
        var probs = new float[windows];
        for (int w = 0; w < windows; w++)
        {
            int offset = w * WindowSamples;
            int len = Math.Min(WindowSamples, samples.Length - offset);
            probs[w] = _trimStream.Window(samples.Slice(offset, len));
        }
        return SileroSpeechTimestamps.Compute(probs, samples.Length, options);
    }

    // Trims a 16 kHz mono buffer to its speech, concatenating the detected spans.
    // Returns an empty buffer (SpeechSegments = 0) when no speech is found — the
    // caller drops the utterance rather than handing silence/noise to the ASR
    // backend. SpeechSegments carries the span count for observability.
    public SpeechTrimResult Trim(float[] samples, SileroVadOptions options)
    {
        IReadOnlyList<SpeechSegment> segments = DetectSpeech(samples, options);
        if (segments.Count == 0)
            return new SpeechTrimResult(Array.Empty<float>(), 0);

        int total = 0;
        for (int i = 0; i < segments.Count; i++) total += segments[i].LengthSamples;

        var trimmed = new float[total];
        int o = 0;
        foreach (SpeechSegment s in segments)
        {
            Array.Copy(samples, s.StartSample, trimmed, o, s.LengthSamples);
            o += s.LengthSamples;
        }
        return new SpeechTrimResult(
            trimmed, segments.Count, segments[0].StartSample, segments[^1].EndSample);
    }

    public void Reset() => _trimStream.Reset();

    public void Dispose() => _session.Dispose();
}

// One continuous stretch of 16 kHz sound as Silero hears it: the recurrent
// state and the 64-sample context carried from window to window, and the
// samples given that do not fill a window yet. Single-threaded: one owner
// feeds it, in order.
public sealed class SileroStream
{
    private const int SampleRate     = SileroSpeechTimestamps.SampleRate;     // 16000
    private const int WindowSamples  = SileroSpeechTimestamps.WindowSamples;  // 512
    private const int ContextSamples = 64;
    private const int StateLength    = 2 * 1 * 128;

    private readonly OnnxModelSession _session;

    // Recurrent state (zeros = initial) and the rolling context prefix, both
    // reused across windows. The 'sr' input never changes, so build it once.
    private readonly float[] _state   = new float[StateLength];
    private readonly float[] _context = new float[ContextSamples];
    private readonly float[] _input   = new float[ContextSamples + WindowSamples];
    private readonly long[]  _sr      = new long[] { SampleRate };

    // Samples given to Hears that do not fill a window yet.
    private readonly float[] _pending = new float[WindowSamples];
    private int _pendingCount;

    // Hoisted to fields so a window allocates nothing.
    private readonly float[] _prob1 = new float[1];
    private readonly OnnxTensorInput[] _inputs;
    private readonly float[][] _outputs;

    internal SileroStream(OnnxModelSession session)
    {
        _session = session;
        _inputs = new[]
        {
            OnnxTensorInput.Float("input", _input, new[] { 1, _input.Length }),
            OnnxTensorInput.Float("state", _state, new[] { 2, 1, 128 }),
            OnnxTensorInput.Int64("sr", _sr, new[] { 1 }),
        };
        _outputs = new[] { _prob1, _state };
    }

    // Takes the next samples of the stretch; says whether a window they
    // complete holds a voice, that is reaches threshold. A 50 ms frame (800
    // samples) completes one or two windows; the rest waits for the next call.
    public bool Hears(ReadOnlySpan<float> samples, float threshold)
    {
        bool heard = false;
        while (!samples.IsEmpty)
        {
            int n = Math.Min(WindowSamples - _pendingCount, samples.Length);
            samples[..n].CopyTo(_pending.AsSpan(_pendingCount));
            _pendingCount += n;
            samples = samples[n..];
            if (_pendingCount == WindowSamples)
            {
                heard |= Window(_pending) >= threshold;
                _pendingCount = 0;
            }
        }
        return heard;
    }

    // The probability of a voice in the next window; a short final window is
    // right-padded with zeros.
    internal float Window(ReadOnlySpan<float> window)
    {
        // Build [context | window].
        _context.AsSpan().CopyTo(_input);
        window.CopyTo(_input.AsSpan(ContextSamples));
        if (window.Length < WindowSamples)
            _input.AsSpan(ContextSamples + window.Length).Clear();

        // Outputs land by position — the order the graph and the reference
        // Python (`out, state = ort_outs`) use, robust to the exact output node
        // names: the probability into _prob1, the new state into _state in place
        // for the next window.
        _session.Run(_inputs, _outputs);

        // Next window's context = the last 64 samples of what we just fed.
        _input.AsSpan(_input.Length - ContextSamples).CopyTo(_context);
        return _prob1[0];
    }

    // Back to the start of a stretch: no state, no context, nothing pending.
    public void Reset()
    {
        Array.Clear(_state);
        Array.Clear(_context);
        _pendingCount = 0;
    }
}
