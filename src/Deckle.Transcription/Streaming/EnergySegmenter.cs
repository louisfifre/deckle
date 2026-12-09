using System;
using System.Collections.Generic;
using Deckle.Audio;

namespace Deckle.Transcription;

// Feeds the 1 Hz StreamingHeartbeat. RequiredHangoverFrames is the silence the
// state machine would currently demand to cut; it shrinks as the open
// utterance grows past the ramp.
internal readonly record struct SegmenterSnapshot(
    string State,
    int CurrentUtteranceFrames,
    int RequiredHangoverFrames,
    int TotalUtterancesEmitted);

// ── EnergySegmenter ──────────────────────────────────────────────────────────
//
// State machine that places utterance boundaries on the capture stream. It
// consumes CaptureFrames (50 ms sub-windows + their RAW linear RMS) one at a
// time and emits an Utterance each time a speech span ends. Whether a frame is
// voiced it does not decide itself: it asks an IFrameVoice about every frame,
// in order. In a dictation that is Silero (SileroFrameVoice), so a noise whose
// level changes neither opens an utterance nor keeps one open; while Silero is
// not ready, or after it failed, it is the person's voice level
// (LevelFrameVoice). The name is older than Silero: the segmenter once read
// the energy alone. The floor under which a voiced extent is a blip, not
// speech, also comes from outside: the shared minimum speech
// (StreamingSettings.MinSpeechMs) Silero applies to each span.
//
// Single-threaded by construction: Push and Flush run on the one producer
// thread, so there is no shared mutable state and no lock.
//
// ── Hangover vs margin (the two values people conflate) ───────────────────────
//   Hangover = DECISION delay: how much silence after the last voiced frame
//   before the utterance is declared over, so a brief intra-phrase pause does
//   not split a sentence. It SHRINKS as the utterance grows (see
//   RequiredHangoverFrames). No hard cap: a very long utterance ends on a
//   micro-pause, never mid-word.
//
//   Margin = CUT POSITION. The emitted span ends MarginMs after the last voiced
//   frame. The silence between the margin and the hangover expiry is DROPPED.
//
//   Lead = the sound kept BEFORE the first voiced frame (LeadFrames). Silero
//   hears the start of a word a window or two after it begins, so a span that
//   opened on its first voiced frame lost a soft onset. The lead never counts
//   as speech: the blip floor and the hangover read the voiced extent alone.
//
// All durations resolve to whole 50 ms frames (the capture sub-window size).
internal sealed class EnergySegmenter
{
    // A capture sub-window is a fixed 50 ms / 800-sample frame (the capture's SubWindowAssembler only
    // emits full sub-windows), so every frame carries the same duration.
    private const double FrameMs  = 50.0;
    private const double FrameSec = FrameMs / 1000.0;

    // Continuous silent frames (200 ms) before Progress reports a pause.
    internal const int PauseDisplayFrames = 4;

    // Sound kept before the first voiced frame (300 ms): what the phone's
    // segmenter keeps too. A detector's lag, not a taste, so not a setting.
    internal const int LeadFrames = 6;

    private readonly Action<Utterance> _onUtterance;

    // The voice decision, asked of every frame.
    private readonly IFrameVoice _voice;

    // Derived from settings once, in frame units.
    private readonly int   _hangoverMaxFrames;  // hangover at utterance start
    private readonly int   _hangoverMinFrames;  // hangover floor past the ramp
    private readonly int   _rampStartFrames;    // utterance length above which hangover starts shrinking
    private readonly int   _rampEndFrames;      // utterance length at/above which hangover = min
    private readonly int   _marginFrames;       // trailing silence frames kept after last voiced
    private readonly int   _minVoicedFrames;    // shorter voiced extent → dropped as a blip
    private readonly UnitBezier _hangoverCurve;  // cubic-Bézier easing of the ramp decay

    private enum State { Silence, Speech, Hangover }
    private State _state = State.Silence;

    // Frames of the utterance currently being built (each item is one 50 ms
    // sub-window's samples — a fresh array owned by the producer, safe to hold).
    private readonly List<ReadOnlyMemory<float>> _frames = new();

    // The last silent frames before an utterance opens, at most LeadFrames,
    // none from before the last cut.
    private readonly Queue<ReadOnlyMemory<float>> _lead = new();
    private int  _leadCount;          // frames of _frames before the first voiced one
    private int  _lastVoicedIdx = -1; // index in _frames of the last voiced frame
    private int  _hangoverCount;      // consecutive silent frames seen in Hangover
    private long _utteranceStartFrame;// global frame index where the utterance began

    private long _totalFrames; // monotonic frame counter since construction (for timing)
    private int  _nextIndex;   // emission order counter

    // The voice decided by the level alone.
    public EnergySegmenter(
        EnergySegmenterSettings settings,
        double voiceLevelDbfs,
        int minSpeechMs,
        Action<Utterance> onUtterance,
        double entryMarginDb = VoiceDetector.DefaultEntryMarginDb)
        : this(settings, new LevelFrameVoice(voiceLevelDbfs, entryMarginDb), minSpeechMs, onUtterance)
    {
    }

    public EnergySegmenter(
        EnergySegmenterSettings settings,
        IFrameVoice voice,
        int minSpeechMs,
        Action<Utterance> onUtterance)
    {
        _onUtterance = onUtterance;

        _voice             = voice;
        _hangoverMaxFrames = FramesFromMs(settings.HangoverMaxMs,       min: 1);
        _hangoverMinFrames = FramesFromMs(settings.HangoverMinMs,       min: 1);
        _rampStartFrames   = FramesFromMs(settings.HangoverRampStartMs, min: 1);
        _rampEndFrames     = FramesFromMs(settings.HangoverRampEndMs,   min: 1);
        _marginFrames      = FramesFromMs(settings.MarginMs,            min: 0);
        _minVoicedFrames   = FramesFromMs(minSpeechMs,                  min: 1);
        _hangoverCurve     = new UnitBezier(
            settings.HangoverCurveX1, settings.HangoverCurveY1,
            settings.HangoverCurveX2, settings.HangoverCurveY2);

        // Min must not exceed Max, and RampEnd must not precede RampStart — keep
        // the curve monotone non-increasing even if settings are inconsistent.
        if (_hangoverMinFrames > _hangoverMaxFrames) _hangoverMinFrames = _hangoverMaxFrames;
        if (_rampEndFrames     < _rampStartFrames)   _rampEndFrames     = _rampStartFrames;
    }

    private static int FramesFromMs(int ms, int min)
        => Math.Max(min, (int)Math.Round(ms / FrameMs));

    // Between RampStart and RampEnd the delay eases from max to min along the
    // cubic-Bézier curve (see UnitBezier), which declines from the very start of
    // the ramp (no built-in plateau, whole-frame rounding aside), with entry and
    // exit slopes set by the two control points.
    //
    // The length read here is the speech length (up to the last voiced frame),
    // frozen at the first silent frame. _frames.Count would also count the pause
    // frames: the longer the pause lasted, the shorter the delay it was waiting
    // for, so a pause late in a long utterance cut sooner than the delay shown
    // when it began.
    private int RequiredHangoverFrames()
    {
        int len = VoicedExtent();
        if (len <= _rampStartFrames) return _hangoverMaxFrames;
        if (len >= _rampEndFrames)   return _hangoverMinFrames;

        double p = (double)(len - _rampStartFrames) / (_rampEndFrames - _rampStartFrames);
        double t = _hangoverCurve.Solve(p);
        int frames = (int)Math.Round(_hangoverMaxFrames - (_hangoverMaxFrames - _hangoverMinFrames) * t);
        return Math.Clamp(frames, _hangoverMinFrames, _hangoverMaxFrames);
    }

    // From the first voiced frame to the last one: the lead is not speech.
    private int VoicedExtent() => _lastVoicedIdx + 1 - _leadCount;

    public void Push(CaptureFrame frame)
    {
        long frameIndex = _totalFrames;
        _totalFrames++;

        switch (_state)
        {
            case State.Silence:
                if (_voice.IsVoiced(frame, inUtterance: false))
                {
                    _frames.Clear();
                    _leadCount = _lead.Count;
                    _frames.AddRange(_lead);
                    _lead.Clear();
                    _frames.Add(frame.Samples);
                    _lastVoicedIdx = _leadCount;
                    _hangoverCount = 0;
                    _utteranceStartFrame = frameIndex - _leadCount;
                    _state = State.Speech;
                }
                else
                {
                    _lead.Enqueue(frame.Samples);
                    if (_lead.Count > LeadFrames) _lead.Dequeue();
                }
                break;

            case State.Speech:
                _frames.Add(frame.Samples);
                if (_voice.IsVoiced(frame, inUtterance: true))
                {
                    _lastVoicedIdx = _frames.Count - 1;
                }
                else
                {
                    _state = State.Hangover;
                    _hangoverCount = 1;
                    if (_hangoverCount >= RequiredHangoverFrames()) { EmitOnSilence(); return; }
                }
                break;

            case State.Hangover:
                _frames.Add(frame.Samples);
                // Still inside the utterance: for the level, the exit level,
                // so soft speech between the two levels stays voice.
                bool resumed = _voice.IsVoiced(frame, inUtterance: true);
                if (resumed)
                {
                    // Speech resumed within the hangover — it was an intra-phrase
                    // pause, not the end. Keep building.
                    _lastVoicedIdx = _frames.Count - 1;
                    _hangoverCount = 0;
                    _state = State.Speech;
                }
                else
                {
                    _hangoverCount++;
                    if (_hangoverCount >= RequiredHangoverFrames()) { EmitOnSilence(); return; }
                }
                break;
        }
    }

    // End of capture (Stop / cap). Emits the open utterance with the same margin
    // rule, clamped to what we have, so a Stop mid-word still ships the
    // in-progress speech.
    public void Flush()
    {
        if (_state == State.Silence) return;
        EmitKept(endedOnSilence: false);
        ResetToSilence();
    }

    private void EmitOnSilence()
    {
        EmitKept(endedOnSilence: true);
        ResetToSilence();
    }

    private void EmitKept(bool endedOnSilence)
    {
        int voicedExtent = VoicedExtent();
        int keptCount    = Math.Min(_frames.Count, _lastVoicedIdx + 1 + _marginFrames);
        if (voicedExtent < _minVoicedFrames)
        {
            DeckleWhispSource.Log.SegmenterBlipDropped(
                voicedExtent, (int)Math.Round(voicedExtent * FrameMs));
            return; // blip — dropped
        }

        Emit(keptCount, voicedExtent, _hangoverCount, endedOnSilence);
    }

    private void Emit(int frameCount, int voicedFrames, int hangoverUsedFrames, bool endedOnSilence)
    {
        double startSec = _utteranceStartFrame * FrameSec;
        double endSec   = startSec + frameCount * FrameSec;
        int index = _nextIndex++;
        _onUtterance(new Utterance(Concat(frameCount), index, startSec, endSec, endedOnSilence));

        DeckleWhispSource.Log.SegmenterUtteranceEmitted(
            index, voicedFrames, frameCount, startSec, endSec,
            (int)Math.Round(hangoverUsedFrames * FrameMs));
    }

    internal SegmenterSnapshot Snapshot()
        => new(
            State: _state.ToString(),
            CurrentUtteranceFrames: _state == State.Silence ? 0 : _frames.Count,
            RequiredHangoverFrames: _state == State.Silence ? _hangoverMaxFrames : RequiredHangoverFrames(),
            TotalUtterancesEmitted: _nextIndex);

    // Read only on the producer thread, immediately after Push. This shares
    // the exact frame counter and voice decision used by the cutting decision.
    // The pause gauge reads the same voice decision: a silent frame starts the
    // pause, and a voiced frame ends it.
    //
    // Display debounce: the pause shows only after PauseDisplayFrames of
    // continuous silence, so a 100 ms dip between two syllables never flashes
    // the gauge. Display only: the hangover counter starts at the first silent
    // frame, so the cut falls where it always did.
    internal UtteranceProgress Progress
    {
        get
        {
            bool showsPause = _state == State.Hangover && _hangoverCount >= PauseDisplayFrames;
            return new(
                IsActive: true,
                IsPausing: showsPause,
                SilenceElapsedMs: showsPause ? (int)(_hangoverCount * FrameMs) : 0,
                SilenceRequiredMs: RequiredHangoverFrames() * (int)FrameMs,
                CompletedUtterances: _nextIndex);
        }
    }

    private float[] Concat(int frameCount)
    {
        int total = 0;
        for (int i = 0; i < frameCount; i++) total += _frames[i].Length;

        var result = new float[total];
        int pos = 0;
        for (int i = 0; i < frameCount; i++)
        {
            var span = _frames[i].Span;
            span.CopyTo(result.AsSpan(pos));
            pos += span.Length;
        }
        return result;
    }

    // The voice is reset with the state: an utterance that ended on silence
    // left the level silent already, and a Flush mid-speech must not carry its
    // voiced state into the next take's first frame. Silero keeps what it
    // heard of the stretch (IFrameVoice.Reset).
    private void ResetToSilence()
    {
        _voice.Reset();
        _frames.Clear();
        _lead.Clear();
        _leadCount = 0;
        _lastVoicedIdx = -1;
        _hangoverCount = 0;
        _state = State.Silence;
    }
}
