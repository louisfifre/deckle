using System.Collections.Generic;
using Deckle.Audio;
using Deckle.Transcription;
using Xunit;

namespace Deckle.Transcription.Tests;

// Reference points with TestSettings (frame = 50 ms):
//   hangover 400 ms = 8 frames · margin 150 ms = 3 frames · min 250 ms = 5 frames
//   (voiced extent).
[Trait("Category", "unit")]
public class EnergySegmenterTests
{
    private const int FrameSamples = 800; // 50 ms @ 16 kHz

    private static readonly double VoiceLevel = new CaptureSettings().VoiceLevelDbfs;

    // The shipped minimum speech: 250 ms = 5 frames of voiced extent.
    private static readonly int MinSpeechMs = new StreamingSettings().MinSpeechMs;

    // RMS clearly above the entry level and below the exit level of the
    // default voice level (−45 dBFS ≈ 0.0056 linear).
    private static CaptureFrame Frame(bool voiced)
        => new(new float[FrameSamples], voiced ? 0.1f : 0.0f);

    // Settings used by tests that want the simple, ramp-inactive behaviour:
    // Min == Max means RequiredHangoverFrames stays at 8 regardless of length,
    // and the ramp anchors are pushed far past any synthesis length.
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

        // 3 voiced frames (150 ms) < min 250 ms → dropped when the hangover expires.
        PushN(seg, voiced: true, 3);
        PushN(seg, voiced: false, 8);

        Assert.Empty(got);
    }

    [Fact]
    public void VoicedThenSilenceEmitsOneUtteranceTrimmedToMargin()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        // 10 voiced frames (extent ≥ min), then 8 silences → end on silence.
        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);

        var u = Assert.Single(got);
        // Kept = 10 voiced frames + 3 margin; the 5 silences beyond are dropped.
        Assert.Equal(13, FrameCount(u));
        Assert.Equal(0, u.Index);
        Assert.Equal(0.0, u.StartSec, 3);
        Assert.Equal(0.65, u.EndSec, 3); // 13 × 50 ms
    }

    // A detector hears the start of a word late (Silero by about one frame),
    // so the sound just before the first voiced frame is kept with it.
    [Fact]
    public void TheSoundJustBeforeTheVoiceIsKeptWithTheUtterance()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: false, 10);
        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);

        var u = Assert.Single(got);
        Assert.Equal(EnergySegmenter.LeadFrames + 10 + 3, FrameCount(u));
        Assert.Equal((10 - EnergySegmenter.LeadFrames) * 0.05, u.StartSec, 3);
    }

    // The lead is sound, not voice: it does not lift a blip over the minimum.
    [Fact]
    public void TheLeadDoesNotCountAsSpeech()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: false, 10);
        PushN(seg, voiced: true, 3);
        PushN(seg, voiced: false, 8);

        Assert.Empty(got);
    }

    [Fact]
    public void IntraPhrasePauseShorterThanHangoverDoesNotSplit()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 5);  // pause < hangover (8) → does not split
        PushN(seg, voiced: true, 10);  // resume
        PushN(seg, voiced: false, 8);  // real end

        Assert.Single(got);
    }

    [Fact]
    public void LongSilenceSeparatesTwoUtterances()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);   // → U0 (global frames 0..17)
        PushN(seg, voiced: false, 10);  // inter-utterance silence, dropped (18..27)
        PushN(seg, voiced: true, 10);   // U1 starts at global frame 28
        PushN(seg, voiced: false, 8);   // → U1

        Assert.Equal(2, got.Count);
        Assert.Equal(0, got[0].Index);
        Assert.Equal(1, got[1].Index);
        // U1's first voiced frame is 28; the lead before it is kept with it.
        Assert.Equal((28 - EnergySegmenter.LeadFrames) * 0.05, got[1].StartSec, 3);
    }

    [Fact]
    public void HangoverShrinksPastRampSoShortPauseCutsLongUtterance()
    {
        var got = new List<Utterance>();
        // Synthesis-sized ramp: max 400 ms (8 frames) → min 100 ms (2 frames),
        // ramp 500 ms (10 frames) → 1000 ms (20 frames). Past 20 frames the
        // required hangover is the floor (2 frames), so a 3-frame pause cuts
        // where it normally wouldn't.
        var settings = new EnergySegmenterSettings
        {
            HangoverMaxMs       = 400,
            HangoverMinMs       = 100,
            HangoverRampStartMs = 500,
            HangoverRampEndMs   = 1_000,
        };
        var seg = new EnergySegmenter(settings, VoiceLevel, minSpeechMs: 50, got.Add);

        PushN(seg, voiced: true, 25);  // length 25 ≥ 20 → at the floor
        PushN(seg, voiced: false, 3);  // 3 ≥ 2 → cuts

        Assert.Single(got);
    }

    // Past the end of the ramp the delay is the floor and nothing else: the cut
    // lands on the floor's own frame, not one before, and keeps the speech plus
    // what the pause gave of the margin (the pause is shorter than the margin
    // here, so everything collected is kept).
    [Fact]
    public void PastTheRampTheCutLandsExactlyOnTheFloorFrame()
    {
        var got = new List<Utterance>();
        var settings = new EnergySegmenterSettings
        {
            HangoverMaxMs       = 400,
            HangoverMinMs       = 100,   // floor: 2 frames
            HangoverRampStartMs = 500,
            HangoverRampEndMs   = 1_000, // ramp ends at 20 frames
        };
        var seg = new EnergySegmenter(settings, VoiceLevel, minSpeechMs: 50, got.Add);

        PushN(seg, voiced: true, 25);
        Assert.Equal(2, seg.Snapshot().RequiredHangoverFrames);

        seg.Push(Frame(voiced: false));
        Assert.Empty(got);               // 1 silent frame < floor

        seg.Push(Frame(voiced: false));  // 2 = floor → cut
        var u = Assert.Single(got);
        Assert.Equal(27, FrameCount(u)); // 25 voiced + 2 silent (margin 3 not reached)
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
        // The shaped late-drop curve at p=0.5 yields a far longer hangover than the
        // linear baseline (55) — pin the exact value, not merely "greater than".
        Assert.Equal(92, lateSeg.Snapshot().RequiredHangoverFrames);
    }

    [Fact]
    public void HangoverStaysAtMaxBeforeRamp()
    {
        var got = new List<Utterance>();
        // The ramp anchors sit past any test length, so a 5-frame pause
        // (intra-phrase) must NOT split.
        var settings = new EnergySegmenterSettings
        {
            HangoverMaxMs       = 400,
            HangoverMinMs       = 100,
            HangoverRampStartMs = 5_000,
            HangoverRampEndMs   = 6_000,
        };
        var seg = new EnergySegmenter(settings, VoiceLevel, minSpeechMs: 50, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 5);  // 5 < hangover max 8 → does not split
        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8);  // real end

        Assert.Single(got);
    }

    // The entry margin gates the opening of an utterance: with a positive
    // margin, a frame between the level and the entry does not open one, a
    // frame at the entry does. Levels come from a detector with the same margin.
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

        // The frame between the thresholds opened nothing; it is kept only as
        // the lead of the utterance the entry frame opens.
        seg.Push(FrameAtDbfs(detector.EntryDbfs));
        Assert.Equal(2, seg.Snapshot().CurrentUtteranceFrames);
    }

    // A dip of two silent frames (100 ms) between syllables is not a pause the
    // person should see: the gauge waits for 4 continuous silent frames.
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

    // The display waits, the cut does not: the hangover counts from the first
    // silent frame, so the 8th silent frame (400 ms) cuts, with the pause shown
    // from the 4th. Kept = 10 voiced + 3 margin.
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

        seg.Push(Frame(voiced: false)); // 8th silent frame

        var u = Assert.Single(got);
        Assert.Equal(13, FrameCount(u));
    }

    // Linear curve, ramp 10 → 20 frames, delay 8 → 2 frames. After 12 voiced
    // frames the delay is 7 (p = 0.2). With the old length (voiced + pause frames)
    // the delay shrank as the pause went on and the cut fell on the 4th silent
    // frame. Now it is frozen at the first silent frame.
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

        PushN(seg, voiced: true, 10); // Stop en pleine parole, aucun silence
        seg.Flush();

        var u = Assert.Single(got);
        Assert.Equal(10, FrameCount(u)); // whole buffer kept (no tail)
    }

    [Fact]
    public void FlushWithNoOpenUtteranceEmitsNothing()
    {
        var got = new List<Utterance>();
        var seg = new EnergySegmenter(TestSettings(), VoiceLevel, MinSpeechMs, got.Add);

        PushN(seg, voiced: true, 10);
        PushN(seg, voiced: false, 8); // → one utterance emitted, back to Silence
        seg.Flush();                  // rien d'ouvert → no-op

        Assert.Single(got);
    }
}
