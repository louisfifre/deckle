using System.Collections.Generic;
using Deckle.Audio;
using Deckle.Transcription;
using Xunit;

namespace Deckle.Transcription.Tests;

[Trait("Category", "unit")]
public class EnergySegmenterTests
{
    private const int FrameSamples = 800;

    private static readonly double VoiceLevel = new CaptureSettings().VoiceLevelDbfs;

    private static readonly int MinSpeechMs = new StreamingSettings().MinSpeechMs;

    private static CaptureFrame Frame(bool voiced)
        => new(new float[FrameSamples], voiced ? 0.1f : 0.0f);

    private static CaptureFrame FrameAtDbfs(double dbfs)
        => new(new float[FrameSamples], (float)System.Math.Pow(10.0, dbfs / 20.0));

    private static EnergySegmenterSettings TestSettings()
        => new()
        {
            HangoverMaxMs       = 400,
            HangoverMinMs       = 400,
            HangoverRampStartMs = 1_000_000,
            HangoverRampEndMs   = 1_000_000,
        };

    private static void PushN(EnergySegmenter seg, bool voiced, int n)
    {
        for (int i = 0; i < n; i++) seg.Push(Frame(voiced));
    }

    private static int FrameCount(Utterance u) => u.Samples.Length / FrameSamples;

    [Fact]
    public void PureSilenceEmitsNothing()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: false, 20);
        seg.Flush();

        Assert.Empty(got);
    }

    [Fact]
    public void ShortBurstBelowMinIsDroppedAsBlip()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 3);
        PushN(seg, voiced: false, 8);

        Assert.Empty(got);
    }

    [Fact]
    public void VoicedThenSilenceEmitsOneUtteranceTrimmedToMargin()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);

        var u = Assert.Single(got);
        Assert.Equal(13, FrameCount(u));
        Assert.Equal(0, u.Index);
        Assert.Equal(0.0, u.StartSec, 3);
        Assert.Equal(0.65, u.EndSec, 3);
    }

    [Fact]
    public void IntraPhrasePauseShorterThanHangoverDoesNotSplit()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 5);
        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);

        Assert.Single(got);
    }

    [Fact]
    public void LongSilenceSeparatesTwoUtterances()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);
        PushN(seg, voiced: false, 10);
        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);

        Assert.Equal(2, got.Count);
        Assert.Equal(0, got[0].Index);
        Assert.Equal(1, got[1].Index);
        Assert.Equal(1.40, got[1].StartSec, 3);
    }

    [Fact]
    public void HangoverShrinksPastRampSoShortPauseCutsLongUtterance()
    {
        var got = new List<Utterance>();
        var settings = new EnergySegmenterSettings
        {
            HangoverMaxMs       = 400,
            HangoverMinMs       = 100,
            HangoverRampStartMs = 500,
            HangoverRampEndMs   = 1_000,
        };
        var seg = new EnergySegmenter(settings, VoiceLevel, minSpeechMs: 50, got.Add);

        PushN(seg, voiced: true, 25);
        PushN(seg, voiced: false, 3);

        Assert.Single(got);
    }

    [Fact]
    public void PastTheRampTheCutLandsExactlyOnTheFloorFrame()
    {
        var got = new List<Utterance>();
        var settings = new EnergySegmenterSettings
        {
            HangoverMaxMs       = 400,
            HangoverMinMs       = 100,
            HangoverRampStartMs = 500,
            HangoverRampEndMs   = 1_000,
        };
        var seg = new EnergySegmenter(settings, VoiceLevel, minSpeechMs: 50, got.Add);

        PushN(seg, voiced: true, 25);
        Assert.Equal(2, seg.Snapshot().RequiredHangoverFrames);

        seg.Push(Frame(voiced: false));
        Assert.Empty(got);

        seg.Push(Frame(voiced: false));
        var u = Assert.Single(got);
        Assert.Equal(27, FrameCount(u));
        Assert.True(u.EndedOnSilence);
    }

    [Fact]
    public void BezierControlPointsShapeIntermediateHangover()
    {
        var linear = new EnergySegmenterSettings
        {
            HangoverMaxMs       = 5_000,
            HangoverMinMs       = 500,
            HangoverRampStartMs = 1_000,
            HangoverRampEndMs   = 5_000,
            HangoverCurveX1     = 0.0,
            HangoverCurveY1     = 0.0,
            HangoverCurveX2     = 1.0,
            HangoverCurveY2     = 1.0,
        };

        var lateDrop = new EnergySegmenterSettings
        {
            HangoverMaxMs       = linear.HangoverMaxMs,
            HangoverMinMs       = linear.HangoverMinMs,
            HangoverRampStartMs = linear.HangoverRampStartMs,
            HangoverRampEndMs   = linear.HangoverRampEndMs,
            HangoverCurveX1     = 0.85,
            HangoverCurveY1     = 0.10,
            HangoverCurveX2     = 0.90,
            HangoverCurveY2     = 0.25,
        };

        var linearSeg = new EnergySegmenter(linear, VoiceLevel, minSpeechMs: 50, _ => { });
        var lateSeg = new EnergySegmenter(lateDrop, VoiceLevel, minSpeechMs: 50, _ => { });

        PushN(linearSeg, voiced: true, 60);
        PushN(lateSeg, voiced: true, 60);

        Assert.Equal(55, linearSeg.Snapshot().RequiredHangoverFrames);
        Assert.Equal(92, lateSeg.Snapshot().RequiredHangoverFrames);
    }

    [Fact]
    public void HangoverStaysAtMaxBeforeRamp()
    {
        var got = new List<Utterance>();
        var settings = new EnergySegmenterSettings
        {
            HangoverMaxMs       = 400,
            HangoverMinMs       = 100,
            HangoverRampStartMs = 5_000,
            HangoverRampEndMs   = 6_000,
        };
        var seg = new EnergySegmenter(settings, VoiceLevel, minSpeechMs: 50, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 5);
        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);

        Assert.Single(got);
    }

    [Fact]
    public void WithAPositiveMarginOnlyAFrameAtTheEntryOpensAnUtterance()
    {
        const double margin = 3.0;
        var detector = new VoiceDetector(VoiceLevel, margin);
        double between = (detector.ExitDbfs + detector.EntryDbfs) / 2;
        var seg = new EnergySegmenter(
            TestSettings(), VoiceLevel, MinSpeechMs, _ => { }, entryMarginDb: margin);

        seg.Push(FrameAtDbfs(between));
        Assert.Equal(0, seg.Snapshot().CurrentUtteranceFrames);

        seg.Push(FrameAtDbfs(detector.EntryDbfs));
        Assert.Equal(1, seg.Snapshot().CurrentUtteranceFrames);
    }

    [Fact]
    public void ADipOf100MsNeverReportsAPause()
    {
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, _ => { });

        PushN(seg, voiced: true, 10);
        for (int i = 0; i < 2; i++)
        {
            seg.Push(Frame(voiced: false));
            Assert.False(seg.Progress.IsPausing);
            Assert.Equal(0, seg.Progress.SilenceElapsedMs);
        }
        seg.Push(Frame(voiced: true));
        Assert.False(seg.Progress.IsPausing);
    }

    [Fact]
    public void TheCutLandsExactlyAtTheRequiredFramesWhateverTheDisplayDebounce()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        for (int silent = 1; silent <= 7; silent++)
        {
            seg.Push(Frame(voiced: false));
            Assert.Empty(got);
            Assert.Equal(silent >= EnergySegmenter.PauseDisplayFrames, seg.Progress.IsPausing);
        }
        Assert.Equal(350, seg.Progress.SilenceElapsedMs);

        seg.Push(Frame(voiced: false));

        var u = Assert.Single(got);
        Assert.Equal(13, FrameCount(u));
    }

    [Fact]
    public void ALatePauseDoesNotShortenTheRequiredDelay()
    {
        var got = new List<Utterance>();
        var settings = new EnergySegmenterSettings
        {
            HangoverMaxMs       = 400,
            HangoverMinMs       = 100,
            HangoverRampStartMs = 500,
            HangoverRampEndMs   = 1_000,
            HangoverCurveX1     = 0.0,
            HangoverCurveY1     = 0.0,
            HangoverCurveX2     = 1.0,
            HangoverCurveY2     = 1.0,
        };
        var seg = new EnergySegmenter(settings, VoiceLevel, minSpeechMs: 50, got.Add);

        PushN(seg, voiced: true, 12);
        int required = seg.Snapshot().RequiredHangoverFrames;
        Assert.Equal(7, required);

        for (int silent = 1; silent < required; silent++)
        {
            seg.Push(Frame(voiced: false));
            Assert.Empty(got);
            Assert.Equal(required, seg.Snapshot().RequiredHangoverFrames);
            Assert.Equal(required * 50, seg.Progress.SilenceRequiredMs);
        }

        seg.Push(Frame(voiced: false));
        Assert.Single(got);
    }

    [Fact]
    public void FlushMidWordKeepsInProgressSpeech()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        seg.Flush();

        var u = Assert.Single(got);
        Assert.Equal(10, FrameCount(u));
    }

    [Fact]
    public void FlushWithNoOpenUtteranceEmitsNothing()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);
        seg.Flush();

        Assert.Single(got);
    }
}
