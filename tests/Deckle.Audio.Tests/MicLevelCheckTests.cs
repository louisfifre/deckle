using System;
using Deckle.Audio;
using Xunit;

namespace Deckle.Audio.Tests;

[Trait("Category", "unit")]
public class MicLevelCheckTests
{
    private const double SampleRate = TranscriptionPreprocessor.SampleRate;

    private static float[] SineAtDbfs(double dbfs, double seconds = 1.0)
    {
        double amp = Math.Sqrt(2.0) * Math.Pow(10.0, dbfs / 20.0);
        int n = (int)(SampleRate * seconds);
        var x = new float[n];
        double w = 2.0 * Math.PI * 440.0 / SampleRate;
        for (int i = 0; i < n; i++) x[i] = (float)(amp * Math.Sin(w * i));
        return x;
    }

    private const double Target = -20.0;

    private static readonly double VoiceLevel = new CaptureSettings().VoiceLevelDbfs;

    private static float[] MicBelowTarget(double deficitDb) => SineAtDbfs(Target - deficitDb);

    private static PreprocessingSettings AtTarget(double targetDbfs = Target) => new()
    {
        Enabled = true,
        TargetRmsDbfs = (float)targetDbfs,
        MaxMakeupGainDb = 24f,
    };

    [Fact]
    public void QuietMicIsRecommended()
    {
        double deficit = MicLevelCheck.RecommendDeltaDb + 6.0;
        var a = MicLevelCheck.Assess(MicBelowTarget(deficit), AtTarget(), VoiceLevel);

        Assert.True(a.HasSignal);
        Assert.Equal(PreprocessingAdvice.Recommended, a.Advice);
        Assert.Equal(Target - deficit, a.RawRmsDbfs, 1.0);
    }

    [Fact]
    public void MicAlreadyAtTargetIsNotNeeded()
    {
        var a = MicLevelCheck.Assess(SineAtDbfs(Target), AtTarget(), VoiceLevel);

        Assert.Equal(PreprocessingAdvice.NotNeeded, a.Advice);
    }

    [Fact]
    public void SlightlyQuietMicIsMarginal()
    {
        double deficit = (MicLevelCheck.MarginalDeltaDb + MicLevelCheck.RecommendDeltaDb) / 2;
        var a = MicLevelCheck.Assess(MicBelowTarget(deficit), AtTarget(), VoiceLevel);

        Assert.Equal(PreprocessingAdvice.Marginal, a.Advice);
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(0.5)]
    public void TheMarginalBarSeparatesNotNeededFromMarginal(double offsetDb)
    {
        var a = MicLevelCheck.Assess(
            MicBelowTarget(MicLevelCheck.MarginalDeltaDb + offsetDb), AtTarget(), VoiceLevel);

        Assert.Equal(
            offsetDb < 0 ? PreprocessingAdvice.NotNeeded : PreprocessingAdvice.Marginal,
            a.Advice);
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(0.5)]
    public void TheRecommendBarSeparatesMarginalFromRecommended(double offsetDb)
    {
        var a = MicLevelCheck.Assess(
            MicBelowTarget(MicLevelCheck.RecommendDeltaDb + offsetDb), AtTarget(), VoiceLevel);

        Assert.Equal(
            offsetDb < 0 ? PreprocessingAdvice.Marginal : PreprocessingAdvice.Recommended,
            a.Advice);
    }

    [Fact]
    public void ProcessedLevelLandsNearTargetForAQuietMic()
    {
        var a = MicLevelCheck.Assess(MicBelowTarget(12.0), AtTarget(), VoiceLevel);

        Assert.Equal(Target, a.ProcessedRmsDbfs, 1.5);
    }

    [Theory]
    [InlineData(-30.0, -45.0)]
    [InlineData(-50.0, -40.0)]
    public void ASteadyVoiceReadsItsMarginToTheVoiceLevel(double voiceDbfs, double voiceLevelDbfs)
    {
        var a = MicLevelCheck.Assess(SineAtDbfs(voiceDbfs), AtTarget(), voiceLevelDbfs);

        Assert.Equal(voiceDbfs - voiceLevelDbfs, a.VoiceMarginDb, 1.0);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void TheMarginFollowsTheLoudFramesNotTheAverage()
    {
        const double Level = -45.0;
        const double Words = -40.0;
        float[] pcm = FramesAt(Words, loudFrames: 12, quietDbfs: -70.0, totalFrames: 100);

        var a = MicLevelCheck.Assess(pcm, AtTarget(), Level);

        Assert.True(a.RawRmsDbfs < Level, $"average {a.RawRmsDbfs:F1} dBFS");
        Assert.Equal(Words - Level, a.VoiceMarginDb, 0.5);
    }

    [Fact]
    public void TheVoicedShareIsTheShareOfFramesAtOrAboveTheVoiceLevel()
    {
        float[] pcm = FramesAt(-35.0, loudFrames: 30, quietDbfs: -70.0, totalFrames: 100);

        var a = MicLevelCheck.Assess(pcm, AtTarget(), -45.0);

        Assert.Equal(0.30, a.VoicedShare, 3);
    }

    [Fact]
    public void ThePerFrameReadingTakesTheNinetiethPercentile()
    {
        var frames = new List<float>();
        for (int i = 0; i < 10; i++)
            frames.AddRange(FrameAt(-80.0 + 5.0 * i));

        var reading = MicFrameLevels.Measure(frames.ToArray(), -45.0);

        Assert.Equal(10, reading.Frames);
        Assert.Equal(-40.0, reading.LoudestTenthDbfs, 0.1);
        Assert.Equal(0.3, reading.VoicedShare, 3);
    }

    [Fact]
    public void NoSignalHasNoVoicedFrame()
    {
        var a = MicLevelCheck.Assess(new float[16_000], AtTarget(), VoiceLevel);

        Assert.Equal(0.0, a.VoicedShare);
    }

    private static float[] FrameAt(double dbfs)
    {
        double amp = Math.Sqrt(2.0) * Math.Pow(10.0, dbfs / 20.0);
        var x = new float[MicFrameLevels.FrameSamples];
        double w = 2.0 * Math.PI * 440.0 / SampleRate;
        for (int i = 0; i < x.Length; i++) x[i] = (float)(amp * Math.Sin(w * i));
        return x;
    }

    private static float[] FramesAt(double loudDbfs, int loudFrames, double quietDbfs, int totalFrames)
    {
        var x = new List<float>(totalFrames * MicFrameLevels.FrameSamples);
        int step = totalFrames / loudFrames;
        int placed = 0;
        for (int f = 0; f < totalFrames; f++)
        {
            bool loud = placed < loudFrames && f % step == 0;
            if (loud) placed++;
            x.AddRange(FrameAt(loud ? loudDbfs : quietDbfs));
        }
        return x.ToArray();
    }

    [Fact]
    public void EmptyCaptureHasNoSignal()
    {
        var a = MicLevelCheck.Assess(Array.Empty<float>(), AtTarget(), VoiceLevel);

        Assert.False(a.HasSignal);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ADigitallySilentCaptureHasNoSignalAndNoRecommendation()
    {
        var a = MicLevelCheck.Assess(new float[16_000], AtTarget(), VoiceLevel);

        Assert.False(a.HasSignal);
        Assert.Equal(PreprocessingAdvice.NotNeeded, a.Advice);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AVeryQuietButNonZeroCaptureStillHasASignal()
    {
        var a = MicLevelCheck.Assess(SineAtDbfs(-80.0), AtTarget(), VoiceLevel);

        Assert.True(a.HasSignal);
        Assert.Equal(PreprocessingAdvice.Recommended, a.Advice);
    }
}
