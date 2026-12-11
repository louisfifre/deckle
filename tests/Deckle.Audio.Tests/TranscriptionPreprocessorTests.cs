using System;
using Deckle.Audio;
using Xunit;

namespace Deckle.Audio.Tests;

[Trait("Category", "unit")]
public class TranscriptionPreprocessorTests
{
    private const double SampleRate = TranscriptionPreprocessor.SampleRate;

    private static float[] Sine(double freqHz, double amplitude, double seconds = 1.0)
    {
        int n = (int)(SampleRate * seconds);
        var x = new float[n];
        double w = 2.0 * Math.PI * freqHz / SampleRate;
        for (int i = 0; i < n; i++) x[i] = (float)(amplitude * Math.Sin(w * i));
        return x;
    }

    private static PreprocessingSettings Bypassed() => new()
    {
        Enabled           = true,
        HighPassEnabled   = false,
        GateEnabled       = false,
        CompressorEnabled = false,
        MaxMakeupGainDb   = 0f,
        LimiterEnabled    = false,
    };

    private static double Dbfs(double linearRms) => 20.0 * Math.Log10(linearRms);

    [Fact]
    public void MakeupGainLiftsQuietSignalToTarget()
    {
        double amp = Math.Sqrt(2.0) * Math.Pow(10.0, -35.0 / 20.0);
        var input = Sine(440, amp);

        var s = Bypassed();
        s.MaxMakeupGainDb = 30f;
        s.TargetRmsDbfs   = -20f;

        var r = TranscriptionPreprocessor.Process(input, s);

        Assert.Equal(-20.0, r.OutputRmsDbfs, 1.0);
    }

    [Fact]
    public void MakeupGainIsClampedToMaxBoost()
    {
        double amp = Math.Sqrt(2.0) * Math.Pow(10.0, -60.0 / 20.0);
        var input = Sine(440, amp);

        var s = Bypassed();
        s.MaxMakeupGainDb = 24f;
        s.TargetRmsDbfs   = -20f;

        var r = TranscriptionPreprocessor.Process(input, s);

        Assert.Equal(-36.0, r.OutputRmsDbfs, 1.0);
        Assert.Equal(24.0, r.MakeupGainDb, 0.01);
    }

    [Fact]
    public void LimiterKeepsEveryOutputSampleBelowCeiling()
    {
        var input = Sine(440, 0.1);

        var s = Bypassed();
        s.MaxMakeupGainDb  = 60f;
        s.TargetRmsDbfs    = 0f;
        s.LimiterEnabled   = true;
        s.LimiterCeilingDbfs = -1f;

        var r = TranscriptionPreprocessor.Process(input, s);

        double ceiling = Math.Pow(10.0, -1.0 / 20.0);
        Assert.True(r.OutputPeak <= ceiling + 1e-4,
            $"peak {r.OutputPeak} exceeded ceiling {ceiling}");
    }

    [Fact]
    public void HighPassAttenuatesSubBassFarMoreThanSpeechBand()
    {
        var s = Bypassed();
        s.HighPassEnabled = true;
        s.HighPassHz      = 90f;

        var sub    = TranscriptionPreprocessor.Process(Sine(50, 0.5), s);
        var speech = TranscriptionPreprocessor.Process(Sine(1000, 0.5), s);

        Assert.True(speech.OutputRmsDbfs - sub.OutputRmsDbfs >= 6.0,
            $"speech {speech.OutputRmsDbfs:F1} dBFS vs sub {sub.OutputRmsDbfs:F1} dBFS");
    }

    [Fact]
    public void SignalAlreadyAtTargetPassesThroughApproximatelyUnchanged()
    {
        double amp = Math.Sqrt(2.0) * Math.Pow(10.0, -20.0 / 20.0);
        var input = Sine(440, amp);

        var s = new PreprocessingSettings
        {
            Enabled           = true,
            HighPassEnabled   = false,
            GateEnabled       = false,
            CompressorEnabled = false,
            TargetRmsDbfs     = -20f,
            MaxMakeupGainDb   = 24f,
            LimiterEnabled    = true,
            LimiterCeilingDbfs = -1f,
        };

        var r = TranscriptionPreprocessor.Process(input, s);

        Assert.Equal(-20.0, r.OutputRmsDbfs, 0.5);
    }

    [Fact]
    public void EmptyBufferReturnsEmptyWithNeutralMetrics()
    {
        var r = TranscriptionPreprocessor.Process(Array.Empty<float>(), Bypassed());

        Assert.Empty(r.Pcm);
        Assert.Equal(0.0, r.MakeupGainDb, 0.01);
    }

    [Fact]
    public void ProcessDoesNotMutateInputBuffer()
    {
        var input = Sine(440, 0.3);
        var copy = (float[])input.Clone();

        var s = Bypassed();
        s.HighPassEnabled = true;
        s.CompressorEnabled = true;
        s.MaxMakeupGainDb = 24f;
        s.LimiterEnabled = true;
        TranscriptionPreprocessor.Process(input, s);

        Assert.Equal(copy, input);
    }

    [Fact]
    public void ProcessIsDeterministic()
    {
        var input = Sine(440, 0.2);

        var s = new PreprocessingSettings
        {
            Enabled = true, HighPassEnabled = true, CompressorEnabled = true,
            MaxMakeupGainDb = 24f, TargetRmsDbfs = -20f, LimiterEnabled = true,
        };

        var a = TranscriptionPreprocessor.Process(input, s);
        var b = TranscriptionPreprocessor.Process(input, s);

        Assert.Equal(a.Pcm, b.Pcm);
    }
}
