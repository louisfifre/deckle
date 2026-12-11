using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Deckle.Vad.Tests;

[Trait("Category", "unit")]
public class SileroSpeechTimestampsTests
{
    private const int W = SileroSpeechTimestamps.WindowSamples;

    private const float ReleaseHysteresis = 0.15f;
    private const float ReleaseFloor = 0.01f;

    private static float[] Probs(params (float value, int count)[] runs)
        => runs.SelectMany(r => Enumerable.Repeat(r.value, r.count)).ToArray();

    private static List<(int start, int end)> Compute(float[] probs, SileroVadOptions? options = null)
        => SileroSpeechTimestamps
            .Compute(probs, probs.Length * W, options ?? SileroVadOptions.Default)
            .Select(s => (s.StartSample, s.EndSample))
            .ToList();

    [Fact]
    public void PureSilenceYieldsNoSpeech()
    {
        Assert.Empty(Compute(Probs((0.0f, 12))));
    }

    [Fact]
    public void ContinuousSpeechIsOneSpanCoveringTheBuffer()
    {
        var segs = Compute(Probs((0.9f, 20)));
        Assert.Single(segs);
        Assert.Equal((0, 10240), segs[0]);
    }

    [Fact]
    public void ShortBlipBelowMinSpeechIsDropped()
    {
        Assert.Empty(Compute(Probs((0.9f, 3), (0.0f, 6))));
    }

    [Fact]
    public void LongSilenceSplitsIntoTwoSpans()
    {
        var segs = Compute(Probs((0.9f, 10), (0.1f, 5), (0.9f, 10)));
        Assert.Equal(2, segs.Count);
        Assert.Equal((0, 5600), segs[0]);
        Assert.Equal((7200, 12800), segs[1]);
    }

    [Fact]
    public void ShortSilenceBelowMinSilenceDoesNotSplit()
    {
        var segs = Compute(Probs((0.9f, 10), (0.1f, 2), (0.9f, 10)));
        Assert.Single(segs);
        Assert.Equal((0, 11264), segs[0]);
    }

    [Fact]
    public void HysteresisDeadBandKeepsTheSpanOpen()
    {
        var segs = Compute(Probs((0.9f, 10), (0.4f, 3), (0.9f, 10)));
        Assert.Single(segs);
        Assert.Equal((0, 11776), segs[0]);
    }

    [Fact]
    public void TightGapPaddingSplitsTheGapWithoutOverlap()
    {
        var segs = Compute(
            Probs((0.9f, 10), (0.1f, 5), (0.9f, 10)),
            SileroVadOptions.Default with { SpeechPadMs = 100 });

        Assert.Equal(2, segs.Count);
        Assert.Equal((0, 6400), segs[0]);
        Assert.Equal((6400, 12800), segs[1]);
        Assert.True(segs[0].end <= segs[1].start);
    }

    [Fact]
    public void FourWindowSilenceBridgesBelowMinSilence()
    {
        var segs = Compute(Probs((0.9f, 10), (0.1f, 4), (0.9f, 10)));
        Assert.Single(segs);
        Assert.Equal((0, 12288), segs[0]);
    }

    [Fact]
    public void SevenWindowSpeechBelowMinSpeechIsDropped()
    {
        Assert.Empty(Compute(Probs((0.9f, 7), (0.1f, 5))));
    }

    [Fact]
    public void EightWindowSpeechAboveMinSpeechIsKept()
    {
        var segs = Compute(Probs((0.9f, 8), (0.1f, 5)));
        Assert.Single(segs);
        Assert.Equal((0, 4576), segs[0]);
    }

    [Fact]
    public void ShortSpeechTailAtEndOfBufferIsDropped()
    {
        Assert.Empty(Compute(Probs((0.0f, 5), (0.9f, 3))));
    }

    [Fact]
    public void SpeechTailAtEndOfBufferAboveMinSpeechIsKept()
    {
        var segs = Compute(Probs((0.0f, 5), (0.9f, 10)));
        Assert.Single(segs);
        Assert.Equal((2080, 7680), segs[0]);
    }

    [Fact]
    public void TriggerThresholdExactlyStartsSpan()
    {
        var segs = Compute(Probs((SileroVadOptions.Default.Threshold, 20)));
        Assert.Single(segs);
        Assert.Equal((0, 10240), segs[0]);
    }

    [Fact]
    public void ReleaseThresholdExactlyStaysInDeadBand()
    {
        float release = MathF.Max(SileroVadOptions.Default.Threshold - ReleaseHysteresis, ReleaseFloor);
        var segs = Compute(Probs((0.9f, 10), (release, 3), (0.9f, 10)));
        Assert.Single(segs);
        Assert.Equal((0, 11776), segs[0]);
    }
}
