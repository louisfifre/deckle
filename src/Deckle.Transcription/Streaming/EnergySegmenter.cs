using System;
using System.Collections.Generic;
using Deckle.Audio;

namespace Deckle.Transcription;

internal readonly record struct SegmenterSnapshot(
    string State,
    int CurrentUtteranceFrames,
    int RequiredHangoverFrames,
    int TotalUtterancesEmitted);

internal sealed class EnergySegmenter
{
    private const double FrameMs  = 50.0;
    private const double FrameSec = FrameMs / 1000.0;

    internal const int PauseDisplayFrames = 4;

    private readonly Action<Utterance> _onUtterance;

    private readonly VoiceDetector _voice;

    private readonly int   _hangoverMaxFrames;
    private readonly int   _hangoverMinFrames;
    private readonly int   _rampStartFrames;
    private readonly int   _rampEndFrames;
    private readonly int   _marginFrames;
    private readonly int   _minVoicedFrames;
    private readonly UnitBezier _hangoverCurve;

    private enum State { Silence, Speech, Hangover }
    private State _state = State.Silence;

    private readonly List<ReadOnlyMemory<float>> _frames = new();
    private int  _lastVoicedIdx = -1;
    private int  _hangoverCount;
    private long _utteranceStartFrame;

    private long _totalFrames;
    private int  _nextIndex;

    public EnergySegmenter(
        EnergySegmenterSettings settings,
        double voiceLevelDbfs,
        int minSpeechMs,
        Action<Utterance> onUtterance,
        double entryMarginDb = VoiceDetector.DefaultEntryMarginDb)
    {
        _onUtterance = onUtterance;

        _voice             = new VoiceDetector(voiceLevelDbfs, entryMarginDb);
        _hangoverMaxFrames = FramesFromMs(settings.HangoverMaxMs,       min: 1);
        _hangoverMinFrames = FramesFromMs(settings.HangoverMinMs,       min: 1);
        _rampStartFrames   = FramesFromMs(settings.HangoverRampStartMs, min: 1);
        _rampEndFrames     = FramesFromMs(settings.HangoverRampEndMs,   min: 1);
        _marginFrames      = FramesFromMs(settings.MarginMs,            min: 0);
        _minVoicedFrames   = FramesFromMs(minSpeechMs,                  min: 1);
        _hangoverCurve     = new UnitBezier(
            settings.HangoverCurveX1, settings.HangoverCurveY1,
            settings.HangoverCurveX2, settings.HangoverCurveY2);

        if (_hangoverMinFrames > _hangoverMaxFrames) _hangoverMinFrames = _hangoverMaxFrames;
        if (_rampEndFrames     < _rampStartFrames)   _rampEndFrames     = _rampStartFrames;
    }

    private static int FramesFromMs(int ms, int min)
        => Math.Max(min, (int)Math.Round(ms / FrameMs));

    private int RequiredHangoverFrames()
    {
        int len = _lastVoicedIdx + 1;
        if (len <= _rampStartFrames) return _hangoverMaxFrames;
        if (len >= _rampEndFrames)   return _hangoverMinFrames;

        double p = (double)(len - _rampStartFrames) / (_rampEndFrames - _rampStartFrames);
        double t = _hangoverCurve.Solve(p);
        int frames = (int)Math.Round(_hangoverMaxFrames - (_hangoverMaxFrames - _hangoverMinFrames) * t);
        return Math.Clamp(frames, _hangoverMinFrames, _hangoverMaxFrames);
    }

    public void Push(CaptureFrame frame)
    {
        long frameIndex = _totalFrames;
        _totalFrames++;

        switch (_state)
        {
            case State.Silence:
                if (_voice.Push(frame.Rms))
                {
                    _frames.Clear();
                    _frames.Add(frame.Samples);
                    _lastVoicedIdx = 0;
                    _hangoverCount = 0;
                    _utteranceStartFrame = frameIndex;
                    _state = State.Speech;
                }
                break;

            case State.Speech:
                _frames.Add(frame.Samples);
                if (_voice.Push(frame.Rms))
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
                bool resumed = _voice.Resume(frame.Rms);
                if (resumed)
                {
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
        int voicedExtent = _lastVoicedIdx + 1;
        int keptCount    = Math.Min(_frames.Count, voicedExtent + _marginFrames);
        if (voicedExtent < _minVoicedFrames)
        {
            DeckleWhispSource.Log.SegmenterBlipDropped(
                voicedExtent, (int)Math.Round(voicedExtent * FrameMs));
            return;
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

    private void ResetToSilence()
    {
        _voice.Reset();
        _frames.Clear();
        _lastVoicedIdx = -1;
        _hangoverCount = 0;
        _state = State.Silence;
    }
}
