using System.Collections.Generic;
using Deckle.Audio;
using Deckle.Transcription;
using Xunit;

namespace Deckle.Transcription.Tests;

// The judge stands in for Silero: a window's speech probability is its loudest
// sample, so a frame filled with 0.9 is voice and a frame of zeros is silence.
// Durations are fed in 50 ms capture frames; 800 ms is a whole number of both
// frames and 512-sample windows, which keeps the sample arithmetic exact.
[Trait("Category", "unit")]
public sealed class SpeechSegmenterTests
{
    private const int FrameSamples = 800;
    private const float Voice = 0.9f;
    private const float Threshold = 0.5f;

    private static float Loudest(ReadOnlySpan<float> window)
    {
        float max = 0f;
        foreach (float sample in window) max = Math.Max(max, Math.Abs(sample));
        return max;
    }

    private static SpeechSegmenter Segmenter(
        List<Utterance> sink,
        SegmenterSettings? settings = null,
        Func<ReadOnlySpan<float>, float>? judge = null,
        bool noJudge = false)
        => new(settings ?? new SegmenterSettings(), Threshold, noJudge ? null : judge ?? Loudest, sink.Add);

    private static void Feed(SpeechSegmenter segmenter, float level, int ms)
    {
        Assert.Equal(0, ms % 50);
        for (int i = 0; i < ms / 50; i++)
        {
            var samples = new float[FrameSamples];
            Array.Fill(samples, level);
            segmenter.Push(new CaptureFrame(samples, level));
        }
    }

    [Fact]
    public void ASilenceOfTheCutLengthEndsTheUtteranceAndTheNextOneJoinsWithASpace()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 1_050);
        Assert.Single(got);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 1_050);

        Assert.Equal(2, got.Count);
        Assert.False(got[0].StartsParagraph);
        Assert.False(got[1].StartsParagraph);
    }

    [Fact]
    public void ASilenceShorterThanTheCutLengthDoesNotCut()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 900);
        Feed(segmenter, Voice, 800);
        Assert.Empty(got);

        segmenter.Flush();
        Assert.Single(got);
    }

    [Fact]
    public void TheCutWaitsForTheWholeCutLength()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 950);
        Assert.Empty(got);

        Feed(segmenter, 0f, 100);
        Assert.Single(got);
    }

    [Theory]
    [InlineData(5_000, true)]
    [InlineData(6_000, true)]
    [InlineData(4_900, false)]
    public void APauseOfTheParagraphLengthStartsAParagraph(int pauseMs, bool startsParagraph)
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, pauseMs);
        Feed(segmenter, Voice, 800);
        segmenter.Flush();

        Assert.Equal(2, got.Count);
        Assert.False(got[0].StartsParagraph);
        Assert.Equal(startsParagraph, got[1].StartsParagraph);
    }

    [Fact]
    public void TheCutLengthDoesNotChangeAfterAMinuteOfVoice()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, Voice, 60_000);
        Feed(segmenter, 0f, 950);
        Assert.Empty(got);
        Assert.Equal(1_000, segmenter.Progress.SilenceRequiredMs);

        Feed(segmenter, 0f, 100);
        Assert.Single(got);
    }

    [Fact]
    public void AVoicedBlipOf200MsIsDropped()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, 0f, 800);
        Feed(segmenter, Voice, 200);
        Feed(segmenter, 0f, 1_100);
        segmenter.Flush();

        Assert.Empty(got);
    }

    [Fact]
    public void ADroppedBlipDoesNotMoveThePauseThatStartsAParagraph()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 2_400);
        Feed(segmenter, Voice, 200);
        Feed(segmenter, 0f, 2_400);
        Feed(segmenter, Voice, 800);
        segmenter.Flush();

        Assert.Equal(2, got.Count);
        Assert.True(got[1].StartsParagraph);
    }

    [Fact]
    public void TheEmittedAudioRunsFromOneWindowBeforeTheVoiceTo300MsAfterIt()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, 0f, 800);
        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 1_100);

        Utterance utterance = Assert.Single(got);
        int start = 12_800 - 512;
        int end = 25_600 + SpeechSegmenter.CutMarginMs * 16;
        Assert.Equal(end - start, utterance.Samples.Length);
        Assert.Equal(start / 16_000.0, utterance.StartSec, 6);
        Assert.Equal(end / 16_000.0, utterance.EndSec, 6);
        Assert.All(utterance.Samples[..512], sample => Assert.Equal(0f, sample));
        Assert.All(utterance.Samples[512..^4_800], sample => Assert.Equal(Voice, sample));
        Assert.All(utterance.Samples[^4_800..], sample => Assert.Equal(0f, sample));
    }

    [Fact]
    public void WithoutAJudgeTheWholeTakeIsOneUtteranceAtFlush()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got, noJudge: true);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 6_000);
        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 2_000);
        Assert.Empty(got);

        segmenter.Flush();

        Utterance utterance = Assert.Single(got);
        Assert.Equal(9_600 * 16, utterance.Samples.Length);
        Assert.False(utterance.StartsParagraph);
    }

    [Fact]
    public void VoiceHoldsDownToTheReleaseThresholdButOpensOnlyAtTheThreshold()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, 0.4f, 1_500);
        Assert.Equal("Silence", segmenter.Snapshot().State);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0.4f, 1_500);
        Assert.Empty(got);
        Assert.Equal("Speech", segmenter.Snapshot().State);

        Feed(segmenter, 0.3f, 1_100);
        Assert.Single(got);
    }

    [Theory]
    [InlineData(100, 500)]
    [InlineData(10_000, 2_000)]
    public void AnOutOfRangeCutSilenceIsClamped(int configured, int effective)
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got, new SegmenterSettings { CutSilenceMs = configured });

        Feed(segmenter, Voice, 800);
        Assert.Equal(effective, segmenter.Progress.SilenceRequiredMs);

        Feed(segmenter, 0f, effective - 50);
        Assert.Empty(got);
        Feed(segmenter, 0f, 100);
        Assert.Single(got);
    }

    [Theory]
    [InlineData(100, 2_400, false)]
    [InlineData(60_000, 15_200, true)]
    [InlineData(60_000, 14_400, false)]
    public void AnOutOfRangeParagraphPauseIsClamped(int configured, int pauseMs, bool startsParagraph)
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got, new SegmenterSettings { ParagraphPauseMs = configured });

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, pauseMs);
        Feed(segmenter, Voice, 800);
        segmenter.Flush();

        Assert.Equal(2, got.Count);
        Assert.Equal(startsParagraph, got[1].StartsParagraph);
    }

    [Fact]
    public void FlushWithNoOpenUtteranceEmitsNothing()
    {
        var got = new List<Utterance>();
        var segmenter = Segmenter(got);

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 1_100);
        segmenter.Flush();

        Assert.Single(got);
    }

    [Fact]
    public void AJudgeThatThrowsLeavesTheRestOfTheTakeUncutAndLosesNothing()
    {
        var got = new List<Utterance>();
        int calls = 0;
        var segmenter = Segmenter(got, judge: window =>
        {
            if (++calls > 20) throw new InvalidOperationException("model failed");
            return Loudest(window);
        });

        Feed(segmenter, Voice, 800);
        Feed(segmenter, 0f, 2_000);
        Feed(segmenter, Voice, 800);
        Assert.Empty(got);

        segmenter.Flush();

        Assert.Single(got);
        Assert.Equal(3_600 * 16, got[0].Samples.Length);
    }
}
