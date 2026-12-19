using System;
using System.Collections.Generic;
using Deckle.Inference.Onnx;

namespace Deckle.Vad;

// 16 kHz, 512-sample windows, each fed a 64-sample context prefix from the previous window, as the Silero reference does.
public sealed class SileroVad : IDisposable
{
    private const int SampleRate     = SileroSpeechTimestamps.SampleRate;
    private const int WindowSamples  = SileroSpeechTimestamps.WindowSamples;
    private const int ContextSamples = 64;
    private const int StateLength    = 2 * 1 * 128;

    private readonly OnnxModelSession _session;

    private readonly float[] _state   = new float[StateLength];
    private readonly float[] _context = new float[ContextSamples];
    private readonly float[] _input   = new float[ContextSamples + WindowSamples];
    private readonly long[]  _sr      = new long[] { SampleRate };
    private readonly float[] _padded  = new float[WindowSamples];

    private readonly float[] _prob1 = new float[1];
    private readonly OnnxTensorInput[] _inputs;
    private readonly float[][] _outputs;

    public SileroVad(string modelPath)
    {
        _session = new OnnxModelSession(modelPath);
        _inputs = new[]
        {
            OnnxTensorInput.Float("input", _input, new[] { 1, _input.Length }),
            OnnxTensorInput.Float("state", _state, new[] { 2, 1, 128 }),
            OnnxTensorInput.Int64("sr", _sr, new[] { 1 }),
        };
        _outputs = new[] { _prob1, _state };
    }

    public IReadOnlyList<SpeechSegment> DetectSpeech(ReadOnlySpan<float> samples, SileroVadOptions options)
    {
        Reset();
        int windows = (samples.Length + WindowSamples - 1) / WindowSamples;
        var probs = new float[windows];
        for (int w = 0; w < windows; w++)
        {
            int offset = w * WindowSamples;
            int len = Math.Min(WindowSamples, samples.Length - offset);
            if (len == WindowSamples)
            {
                probs[w] = SpeechProbability(samples.Slice(offset, WindowSamples));
                continue;
            }

            samples.Slice(offset, len).CopyTo(_padded);
            _padded.AsSpan(len).Clear();
            probs[w] = SpeechProbability(_padded);
        }
        return SileroSpeechTimestamps.Compute(probs, samples.Length, options);
    }

    public float SpeechProbability(ReadOnlySpan<float> window)
    {
        if (window.Length != WindowSamples)
            throw new ArgumentException($"A window holds {WindowSamples} samples.", nameof(window));

        _context.AsSpan().CopyTo(_input);
        window.CopyTo(_input.AsSpan(ContextSamples));
        float probability = RunWindow();
        _input.AsSpan(_input.Length - ContextSamples).CopyTo(_context);
        return probability;
    }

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

    private float RunWindow()
    {
        _session.Run(_inputs, _outputs);
        return _prob1[0];
    }

    public void Reset()
    {
        Array.Clear(_state);
        Array.Clear(_context);
    }

    public void Dispose() => _session.Dispose();
}
