using System;
using System.Collections.Generic;
using Deckle.Audio;
using Deckle.Transcription;
using Xunit;

namespace Deckle.Transcription.Tests;

// Contract tests for the live progress signal. They feed the same 50 ms frames
// the capture loop emits and keep the emitted utterances as the cut oracle. The
// judge reads a window's loudest sample as its speech probability.
[Trait("Category", "unit")]
public sealed class UtteranceProgressTests
{
    private const int FrameSamples = 800;

    private static float Loudest(ReadOnlySpan<float> window)
    {
        float max = 0f;
        foreach (float sample in window) max = Math.Max(max, sample);
        return max;
    }

    private static SpeechSegmenter Segmenter(List<Utterance> sink)
        => new(new SegmenterSettings { CutSilenceMs = 500 }, 0.5f, Loudest, sink.Add);

    private static void Feed(SpeechSegmenter segmenter, bool voiced, int ms)
    {
        for (int i = 0; i < ms / 50; i++)
        {
            var samples = new float[FrameSamples];
            if (voiced) Array.Fill(samples, 0.9f);
            segmenter.Push(new CaptureFrame(samples, voiced ? 0.9f : 0f));
        }
    }

    // A dictation publishes this before it subscribes to the frames.
    [Fact]
    public void ASegmenterBeforeItsFirstFrameIsActiveWithNoPauseAndNothingCompleted()
    {
        var progress = Segmenter([]).Progress;

        Assert.True(progress.IsActive);
        Assert.False(progress.IsPausing);
        Assert.Equal(0f, progress.Fraction);
        Assert.Equal(0, progress.CompletedUtterances);
        Assert.Equal(500, progress.SilenceRequiredMs);
    }

    [Fact]
    public void ProgressFractionFollowsTheSilenceUntilTheCut()
    {
        var emitted = new List<Utterance>();
        var segmenter = Segmenter(emitted);

        // 800 ms of voice ends on a window edge, so the silence reads exactly.
        Feed(segmenter, voiced: true, 800);
        Feed(segmenter, voiced: false, 150);
        Assert.False(segmenter.Progress.IsPausing);

        Feed(segmenter, voiced: false, 100);
        Assert.Empty(emitted);
        Assert.True(segmenter.Progress.IsPausing);
        Assert.Equal(224, segmenter.Progress.SilenceElapsedMs);
        Assert.Equal(500, segmenter.Progress.SilenceRequiredMs);
        Assert.Equal(224f / 500f, segmenter.Progress.Fraction, 3);

        Feed(segmenter, voiced: false, 300);

        Assert.Single(emitted);
        Assert.Equal(1, segmenter.Progress.CompletedUtterances);
        Assert.False(segmenter.Progress.IsPausing);
        Assert.Equal(0f, segmenter.Progress.Fraction);
    }

    [Fact]
    public void ResumedSpeechClearsPauseProgressWithoutEmitting()
    {
        var emitted = new List<Utterance>();
        var segmenter = Segmenter(emitted);

        Feed(segmenter, voiced: true, 800);
        Feed(segmenter, voiced: false, 300);
        Assert.True(segmenter.Progress.IsPausing);

        Feed(segmenter, voiced: true, 100);

        Assert.Empty(emitted);
        Assert.False(segmenter.Progress.IsPausing);
        Assert.Equal(0, segmenter.Progress.SilenceElapsedMs);
        Assert.Equal(0, segmenter.Progress.CompletedUtterances);
    }

    [Fact]
    public void VoicedNoiseBlipDoesNotIncrementCompletedCount()
    {
        var emitted = new List<Utterance>();
        var segmenter = Segmenter(emitted);

        Feed(segmenter, voiced: false, 800);
        Feed(segmenter, voiced: true, 150);
        Feed(segmenter, voiced: false, 600);

        Assert.Empty(emitted);
        Assert.Equal(0, segmenter.Progress.CompletedUtterances);
        Assert.False(segmenter.Progress.IsPausing);
        Assert.Equal(0f, segmenter.Progress.Fraction);
    }
}
