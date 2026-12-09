using System;
using Deckle.Audio;
using Deckle.Vad;

namespace Deckle.Transcription;

// ── FrameVoice ───────────────────────────────────────────────────────────────
//
// The answer the segmenter asks of each 50 ms frame: is it voice? It is given
// every frame of the take, in order, whatever the segmenter's state, so a
// detector that listens over time (Silero) hears the whole stretch.
//
// inUtterance says whether an utterance is open. Only the level reads it: the
// voice level opens an utterance from its entry level and keeps it open down
// to its exit level (VoiceDetector). Silero answers the same either way.
//
// Reset is called when an utterance closes or the take is flushed. It clears
// what belongs to one utterance, never what a detector has heard of the
// stretch: Silero's memory runs from the start of the take.
internal interface IFrameVoice
{
    bool IsVoiced(CaptureFrame frame, bool inUtterance);
    void Reset();
}

// The voice as the level says it: the frame's RMS against the person's voice
// level (CaptureSettings.VoiceLevelDbfs). The cut used it alone until Silero
// heard each frame; it stays the answer while Silero is not ready, and the
// one a failing Silero falls back to.
internal sealed class LevelFrameVoice : IFrameVoice
{
    private readonly VoiceDetector _detector;

    public LevelFrameVoice(double voiceLevelDbfs, double entryMarginDb = VoiceDetector.DefaultEntryMarginDb)
        => _detector = new VoiceDetector(voiceLevelDbfs, entryMarginDb);

    // Inside an utterance, Resume: the exit level, so soft speech between the
    // two levels stays voice through a pause. Outside, Push from a silent
    // detector: the entry level, the only place the margin applies.
    public bool IsVoiced(CaptureFrame frame, bool inUtterance)
        => inUtterance ? _detector.Resume(frame.Rms) : _detector.Push(frame.Rms);

    public void Reset() => _detector.Reset();
}

// The voice as Silero hears it: a frame is voice when a window it completes
// reaches Threshold. The level plays no part, so a noise whose level changes
// (a road, rain, a room) neither opens an utterance nor keeps one open.
//
// A word is not lost to a window under the threshold: the segmenter keeps a
// margin of sound around the voiced frames and waits a long pause before it
// closes an utterance.
//
// A failure of the model must not lose the dictation: the first one is
// reported, and the level answers for the rest of the take.
internal sealed class SileroFrameVoice : IFrameVoice
{
    // Silero's own default, and the person's choice (9 December 2026). Fixed,
    // not the trim's setting: the trim's threshold says how much of an
    // utterance it keeps, this one what counts as voice at all.
    internal const float Threshold = 0.5f;

    private readonly SileroStream _stream;
    private readonly IFrameVoice _fallback;
    private readonly Action<Exception> _onFailure;
    private bool _failed;

    public SileroFrameVoice(SileroStream stream, IFrameVoice fallback, Action<Exception> onFailure)
    {
        _stream = stream;
        _fallback = fallback;
        _onFailure = onFailure;
        _stream.Reset();
    }

    public bool IsVoiced(CaptureFrame frame, bool inUtterance)
    {
        if (!_failed)
        {
            try
            {
                return _stream.Hears(frame.Samples.Span, Threshold);
            }
            catch (Exception ex)
            {
                _failed = true;
                _onFailure(ex);
            }
        }
        return _fallback.IsVoiced(frame, inUtterance);
    }

    public void Reset() => _fallback.Reset();
}
