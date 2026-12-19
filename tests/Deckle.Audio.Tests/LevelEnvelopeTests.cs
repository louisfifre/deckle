using System;
using System.Linq;
using Deckle.Audio;
using Xunit;

namespace Deckle.Audio.Tests;

[Trait("Category", "unit")]
public class LevelEnvelopeTests
{
    private static float[] Sine(int samples, double rmsDbfs)
    {
        double amp = Math.Sqrt(2.0) * Math.Pow(10.0, rmsDbfs / 20.0);
        double w = 2.0 * Math.PI * 440.0 / TranscriptionPreprocessor.SampleRate;
        var x = new float[samples];
        for (int i = 0; i < samples; i++) x[i] = (float)(amp * Math.Sin(w * i));
        return x;
    }

    [Fact]
    public void ASilentTakeStaysAtTheFloorEverywhere()
    {
        double[] levels = LevelEnvelope.Of(new float[16000]);

        Assert.All(levels, level => Assert.Equal(VoiceLevelMeterScale.SilenceFloorDbfs, level));
    }

    [Fact]
    public void ATakeLoudInItsSecondHalfReadsHigherThere()
    {
        float[] take = [.. new float[8000], .. Sine(8000, -20.0)];

        double[] levels = LevelEnvelope.Of(take);

        int half = levels.Length / 2;
        Assert.True(levels.Skip(half).Min() > levels.Take(half).Max());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(160)]
    [InlineData(161)]
    [InlineData(96000)]
    public void ThereIsOneLevelPerWindowStartedInTheTake(int samples)
    {
        double[] levels = LevelEnvelope.Of(new float[samples]);

        Assert.Equal((int)Math.Ceiling(samples / (double)LevelEnvelope.WindowSamples), levels.Length);
    }

    [Fact]
    public void ThePlaybackTimeFallsInTheWindowBeingHeard()
    {
        Assert.Equal(0, LevelEnvelope.IndexAt(0.0));
        Assert.Equal(3, LevelEnvelope.IndexAt(3.5 * LevelEnvelope.WindowSeconds));
    }
}
