using Xunit;

namespace Deckle.Audio.Tests;

[Trait("Category", "unit")]
public sealed class VoiceLevelMeterScaleTests
{
    private const double Min = VoiceLevelMeterScale.MinDbfs;
    private const double Max = VoiceLevelMeterScale.MaxDbfs;
    private const double Hold = VoiceLevelMeterScale.PeakHoldSeconds;

    [Fact]
    public void TheShippedVoiceLevelSitsInTheMiddleThirdOfTheTrack()
    {
        double f = VoiceLevelMeterScale.Fraction(new CaptureSettings().VoiceLevelDbfs);

        Assert.InRange(f, 1.0 / 3, 2.0 / 3);
    }

    [Fact]
    public void EveryWholeDecibelOnTheScaleIsADetentOfTheSlider()
    {
        double step = VoiceLevelMeterScale.SliderStepDb;
        double span = (Max - Min) / step;

        Assert.Equal(Math.Round(span), span, 9);
        Assert.Equal(0.0, (1.0 / step) % 1.0, 9);
        double fromMin = (new CaptureSettings().VoiceLevelDbfs - Min) / step;
        Assert.Equal(Math.Round(fromMin), fromMin, 9);
    }

    [Fact]
    public void TheTrackRunsFromItsMinimumToItsMaximumLinearly()
    {
        Assert.Equal(0.0, VoiceLevelMeterScale.Fraction(Min));
        Assert.Equal(1.0, VoiceLevelMeterScale.Fraction(Max));
        Assert.Equal(0.5, VoiceLevelMeterScale.Fraction((Min + Max) / 2), 9);
    }

    [Theory]
    [InlineData(-200.0, 0.0)]
    [InlineData(0.0, 1.0)]
    [InlineData(double.NegativeInfinity, 0.0)]
    [InlineData(double.NaN, 0.0)]
    public void ALevelOffTheTrackPinsTheBarAtAnEnd(double dbfs, double expected)
        => Assert.Equal(expected, VoiceLevelMeterScale.Fraction(dbfs));

    [Fact]
    public void ZeroRmsReadsAsTheSilenceFloorUnderTheTrack()
    {
        Assert.Equal(VoiceLevelMeterScale.SilenceFloorDbfs, VoiceLevelMeterScale.RmsToDbfs(0f));
        Assert.True(VoiceLevelMeterScale.SilenceFloorDbfs < Min);
        Assert.Equal(-20.0, VoiceLevelMeterScale.RmsToDbfs(0.1f), 4);
    }

    [Fact]
    public void TheFirstPacketIsTakenAsIs()
        => Assert.Equal(-50.0, VoiceLevelMeterScale.Ballistic(null, -50.0, 10));

    [Fact]
    public void TheBarRisesWithinOnePacketAndFallsOverSeveralHundredMilliseconds()
    {
        double risen = VoiceLevelMeterScale.Ballistic(-60.0, -30.0, 10);
        Assert.True(risen > -35.0, $"rose to {risen}");

        double fallen = VoiceLevelMeterScale.Ballistic(-30.0, -60.0, 10);
        Assert.True(fallen > -32.0, $"fell to {fallen}");

        double afterRelease = VoiceLevelMeterScale.Ballistic(-30.0, -60.0, VoiceLevelMeterScale.ReleaseMs);
        Assert.Equal(-30.0 - 30.0 * (1 - Math.Exp(-1)), afterRelease, 9);
    }

    [Fact]
    public void TheBarMovesByAudioTimeNotByPacketCount()
    {
        double stepped = -30.0;
        for (int i = 0; i < 3; i++) stepped = VoiceLevelMeterScale.Ballistic(stepped, -60.0, 10);

        Assert.Equal(VoiceLevelMeterScale.Ballistic(-30.0, -60.0, 30), stepped, 9);
    }

    [Fact]
    public void APacketWithNoDurationLeavesTheBarWhereItWas()
        => Assert.Equal(-40.0, VoiceLevelMeterScale.Ballistic(-40.0, -10.0, 0));

    [Fact]
    public void ALouderValueTakesThePeakAndRestartsTheHold()
    {
        var (peak, since) = VoiceLevelMeterScale.NextPeak(-40, 0, -30, 0.5);

        Assert.Equal(-30, peak);
        Assert.Equal(0.5, since);
    }

    [Fact]
    public void AQuieterValueLeavesThePeakWhileTheHoldLasts()
    {
        var (peak, since) = VoiceLevelMeterScale.NextPeak(-30, 1.0, -50, 1.0 + Hold * 0.9);

        Assert.Equal(-30, peak);
        Assert.Equal(1.0, since);
    }

    [Fact]
    public void OnceTheHoldRunsOutThePeakFollowsTheLevelDownWithoutHoldingAgain()
    {
        var (peak, since) = VoiceLevelMeterScale.NextPeak(-30, 1.0, -50, 1.0 + Hold);
        Assert.Equal(-50, peak);

        (peak, _) = VoiceLevelMeterScale.NextPeak(peak, since, -55, 1.0 + Hold + 0.05);
        Assert.Equal(-55, peak);
    }
}
