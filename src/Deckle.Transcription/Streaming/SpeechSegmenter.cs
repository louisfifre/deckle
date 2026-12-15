using Deckle.Audio;

namespace Deckle.Transcription;

// Feeds the 1 Hz StreamingHeartbeat. RequiredHangoverFrames is the silence that
// cuts, in 50 ms capture frames; it never changes during a take.
internal readonly record struct SegmenterSnapshot(
    string State,
    int CurrentUtteranceFrames,
    int RequiredHangoverFrames,
    int TotalUtterancesEmitted);

// Places utterance boundaries on the capture stream, with Silero as the only
// judge of voice (specs/dictation/deckle-dictation.md, "They are never cut
// off"). It takes the 50 ms CaptureFrames one at a time, regroups their samples
// into the 512-sample windows Silero reads, and emits an Utterance once a
// silence of the cut length follows the last voiced window. The cut length
// never changes with the utterance's length, and an utterance has no maximum:
// the backend chunks long audio itself.
//
// A window is voiced with Silero's own hysteresis: it enters voice at the
// threshold and stays in voice down to 0.15 below it.
//
// Without a judge (the model is not ready) every window is voice: the take is
// one utterance, emitted at Flush. A judge that throws is dropped for the rest
// of the take the same way, so a model failure never loses what was said.
//
// Single-threaded: Push and Flush run on the one producer thread.
internal sealed class SpeechSegmenter
{
    internal const int CutMarginMs = 300;
    internal const int MinSpeechMs = 250;
    internal const int PauseDisplayMs = 200;

    private const int SamplesPerMs = 16;
    private const int WindowSamples = 512;
    private const int FrameSamples = 800;
    private const int MarginSamples = CutMarginMs * SamplesPerMs;
    private const int MinSpeechSamples = MinSpeechMs * SamplesPerMs;

    private readonly Action<Utterance> _onUtterance;
    private Func<ReadOnlySpan<float>, float>? _judge;
    private readonly float _threshold;
    private readonly float _releaseThreshold;
    private readonly int _cutSilenceMs;
    private readonly long _cutSilenceSamples;
    private readonly long _paragraphSamples;

    private readonly float[] _window = new float[WindowSamples];
    private int _windowFill;
    private long _processed;
    private bool _inVoice;

    private readonly float[] _preRoll = new float[WindowSamples];
    private bool _hasPreRoll;

    // The open utterance: its audio from its first kept sample, and the
    // sample positions, counted from the start of capture, that cut it.
    private bool _open;
    private float[] _audio = new float[1 << 16];
    private int _audioCount;
    private long _startSample;
    private long _firstVoiceSample;
    private long _lastVoiceEnd;

    private long _previousVoiceEnd = -1;
    private int _nextIndex;

    public SpeechSegmenter(
        SegmenterSettings settings,
        float threshold,
        Func<ReadOnlySpan<float>, float>? judge,
        Action<Utterance> onUtterance)
    {
        _onUtterance = onUtterance;
        _judge = judge;
        _threshold = threshold;
        _releaseThreshold = Math.Max(threshold - 0.15f, 0.01f);
        _cutSilenceMs = settings.EffectiveCutSilenceMs;
        _cutSilenceSamples = (long)_cutSilenceMs * SamplesPerMs;
        _paragraphSamples = (long)settings.EffectiveParagraphPauseMs * SamplesPerMs;
    }

    public void Push(CaptureFrame frame)
    {
        ReadOnlySpan<float> samples = frame.Samples.Span;
        while (samples.Length > 0)
        {
            int n = Math.Min(WindowSamples - _windowFill, samples.Length);
            samples[..n].CopyTo(_window.AsSpan(_windowFill));
            _windowFill += n;
            samples = samples[n..];
            if (_windowFill < WindowSamples) continue;

            _windowFill = 0;
            OnWindow();
        }
    }

    // End of capture (Stop / cap): emits the open utterance, the samples not
    // yet a whole window included, so a Stop mid-word still ships it.
    public void Flush()
    {
        if (_open)
        {
            Append(_window.AsSpan(0, _windowFill));
            Emit(silenceMs: 0);
        }
        _windowFill = 0;
        _inVoice = false;
        _hasPreRoll = false;
    }

    private void OnWindow()
    {
        long start = _processed;
        _processed += WindowSamples;
        bool voiced = IsVoiced();

        if (!_open)
        {
            if (!voiced)
            {
                _window.CopyTo(_preRoll, 0);
                _hasPreRoll = true;
                return;
            }
            Open(start);
        }

        Append(_window);
        if (voiced)
        {
            _lastVoiceEnd = _processed;
            return;
        }

        long silence = _processed - _lastVoiceEnd;
        if (silence < _cutSilenceSamples) return;

        Emit((int)(silence / SamplesPerMs));
        _window.CopyTo(_preRoll, 0);
        _hasPreRoll = true;
    }

    private bool IsVoiced()
    {
        if (_judge is null) return true;
        float probability;
        try
        {
            probability = _judge(_window);
        }
        catch (Exception ex)
        {
            _judge = null;
            DeckleWhispSource.Log.SegmenterJudgeFailed(ex.GetType().Name, ex.Message);
            return true;
        }
        _inVoice = probability >= (_inVoice ? _releaseThreshold : _threshold);
        return _inVoice;
    }

    private void Open(long start)
    {
        _open = true;
        _audioCount = 0;
        _startSample = start;
        _firstVoiceSample = start;
        if (_hasPreRoll)
        {
            Append(_preRoll);
            _startSample -= WindowSamples;
        }
        _hasPreRoll = false;
    }

    private void Emit(int silenceMs)
    {
        _open = false;
        long voicedExtent = _lastVoiceEnd - _firstVoiceSample;
        if (voicedExtent < MinSpeechSamples)
        {
            DeckleWhispSource.Log.SegmenterBlipDropped(
                ToFrames(voicedExtent), (int)(voicedExtent / SamplesPerMs));
            return;
        }

        int kept = (int)Math.Min(_audioCount, _lastVoiceEnd + MarginSamples - _startSample);
        // Both ends of the pause fall on window edges, so it reads up to two
        // windows short of the pause spoken: a pause of the paragraph length
        // must still start one.
        bool startsParagraph = _previousVoiceEnd >= 0
            && _firstVoiceSample - _previousVoiceEnd > _paragraphSamples - 2 * WindowSamples;
        _previousVoiceEnd = _lastVoiceEnd;

        double startSec = _startSample / (SamplesPerMs * 1000.0);
        double endSec = startSec + kept / (SamplesPerMs * 1000.0);
        int index = _nextIndex++;
        _onUtterance(new Utterance(_audio.AsSpan(0, kept).ToArray(), index, startSec, endSec, startsParagraph));

        DeckleWhispSource.Log.SegmenterUtteranceEmitted(
            index, ToFrames(voicedExtent), ToFrames(kept), startSec, endSec, silenceMs);
    }

    private void Append(ReadOnlySpan<float> samples)
    {
        if (_audioCount + samples.Length > _audio.Length)
            Array.Resize(ref _audio, Math.Max(_audio.Length * 2, _audioCount + samples.Length));
        samples.CopyTo(_audio.AsSpan(_audioCount));
        _audioCount += samples.Length;
    }

    private static int ToFrames(long samples) => (int)Math.Round(samples / (double)FrameSamples);

    private long SilenceSamples => _open ? _processed - _lastVoiceEnd : 0;

    internal SegmenterSnapshot Snapshot()
        => new(
            State: !_open ? "Silence" : SilenceSamples > 0 ? "Hangover" : "Speech",
            CurrentUtteranceFrames: _open ? ToFrames(_audioCount) : 0,
            RequiredHangoverFrames: _cutSilenceMs / 50,
            TotalUtterancesEmitted: _nextIndex);

    // Read only on the producer thread, right after Push. The pause shows only
    // after PauseDisplayMs of silence, so a dip between two syllables never
    // flashes the gauge; the silence that cuts counts from the last voice.
    internal UtteranceProgress Progress
    {
        get
        {
            int silenceMs = (int)(SilenceSamples / SamplesPerMs);
            bool showsPause = silenceMs >= PauseDisplayMs;
            return new(
                IsActive: true,
                IsPausing: showsPause,
                SilenceElapsedMs: showsPause ? silenceMs : 0,
                SilenceRequiredMs: _cutSilenceMs,
                CompletedUtterances: _nextIndex);
        }
    }
}
