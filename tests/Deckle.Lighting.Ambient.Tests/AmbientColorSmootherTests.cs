using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "unit")]
public sealed class AmbientColorSmootherTests
{
    private const string Key = "light";
    private const double Alpha = 0.30;
    private const double Tick = 1.0 / 50;

    private static readonly SrgbColor Red = new(1f, 0f, 0f);
    private static readonly SrgbColor Blue = new(0f, 0f, 1f);

    [Fact]
    public void TheFirstTargetIsAdoptedWithoutFadeIn()
    {
        var smoother = new AmbientColorSmoother();

        Assert.Equal(Red, smoother.Smooth(Key, Red, Alpha, Tick));
    }

    [Fact]
    public void ALateTickCatchesUpLikeTheTicksItReplaced()
    {
        var steady = new AmbientColorSmoother();
        steady.Smooth(Key, Red, Alpha, Tick);
        steady.Smooth(Key, Blue, Alpha, Tick);
        steady.Smooth(Key, Blue, Alpha, Tick);
        SrgbColor afterRegularTicks = steady.Smooth(Key, Blue, Alpha, Tick);

        var late = new AmbientColorSmoother();
        late.Smooth(Key, Red, Alpha, Tick);
        late.Smooth(Key, Blue, Alpha, Tick);
        SrgbColor afterLateTick = late.Smooth(Key, Blue, Alpha, 2 * Tick);

        Assert.Equal(afterRegularTicks.R, afterLateTick.R, precision: 5);
        Assert.Equal(afterRegularTicks.B, afterLateTick.B, precision: 5);
    }

    [Fact]
    public void AResetKeyAdoptsItsNextTarget()
    {
        var smoother = new AmbientColorSmoother();
        smoother.Smooth(Key, Red, Alpha, Tick);

        smoother.Reset(Key);

        Assert.Equal(Blue, smoother.Smooth(Key, Blue, Alpha, Tick));
    }

    [Fact]
    public void ANaNAlphaDoesNotPoisonTheTrail()
    {
        var smoother = new AmbientColorSmoother();
        smoother.Smooth(Key, Red, Alpha, Tick);

        SrgbColor result = smoother.Smooth(Key, Blue, double.NaN, Tick);
        SrgbColor next = smoother.Smooth(Key, Blue, Alpha, Tick);

        Assert.Equal(Blue, result);
        Assert.Equal(Blue, next);
    }

    [Fact]
    public void ANaNOrOutOfRangeTargetKeepsTheStateFiniteAndInRange()
    {
        var smoother = new AmbientColorSmoother();
        smoother.Smooth(Key, Red, Alpha, Tick);

        smoother.Smooth(Key, new SrgbColor(float.NaN, 2f, -1f), Alpha, Tick);
        SrgbColor next = smoother.Smooth(Key, Red, Alpha, Tick);

        foreach (float channel in new[] { next.R, next.G, next.B })
        {
            Assert.False(float.IsNaN(channel));
            Assert.InRange(channel, 0f, 1f);
        }
    }
    // The change threshold acts on the colour the smoothing aims at, not on
    // the smoothed colour: a slow fade reaches the lights as a glide on every
    // tick, never as steps of the threshold's size (Louis, 2026-12-06).
    [Fact]
    [Trait("Category", "regression")]
    public void ASlowFadeUnderAThresholdGlidesInsteadOfStepping()
    {
        const int Threshold = 8;
        var smoother = new AmbientColorSmoother();
        SrgbColor previous = smoother.Smooth(Key, new SrgbColor(0.2f, 0.2f, 0.2f), Alpha, Tick, Threshold);
        float largestStep = 0f;
        int movingTicks = 0;

        for (int tick = 1; tick <= 200; tick++)
        {
            float level = 0.2f + tick * (1f / 255f) / 3f;
            SrgbColor next = smoother.Smooth(Key, new SrgbColor(level, level, level), Alpha, Tick, Threshold);
            largestStep = Math.Max(largestStep, Math.Abs(next.R - previous.R) * 255f);
            if (next.R != previous.R) movingTicks++;
            previous = next;
        }

        Assert.True(largestStep < 1f, $"largest step {largestStep} byte steps");
        Assert.True(movingTicks > 190, $"moved on {movingTicks} of 200 ticks");
    }

    [Fact]
    public void AChangeUnderTheThresholdKeepsTheLightStill()
    {
        var smoother = new AmbientColorSmoother();
        SrgbColor grey = new(0.5f, 0.5f, 0.5f);
        smoother.Smooth(Key, grey, Alpha, Tick, threshold: 8);

        SrgbColor result = smoother.Smooth(Key, new SrgbColor(0.5f + 2f / 255f, 0.5f, 0.5f), Alpha, Tick, threshold: 8);

        Assert.Equal(grey, result);
    }

    [Fact]
    public void AChangeAtTheThresholdBecomesTheNewAim()
    {
        var smoother = new AmbientColorSmoother();
        smoother.Smooth(Key, new SrgbColor(0.5f, 0.5f, 0.5f), 1.0, Tick, threshold: 8);
        SrgbColor brighter = new(0.5f + 9f / 255f, 0.5f, 0.5f);

        Assert.Equal(brighter, smoother.Smooth(Key, brighter, 1.0, Tick, threshold: 8));
    }

    [Fact]
    public void ExactBlackIsAdoptedWhateverTheThreshold()
    {
        var smoother = new AmbientColorSmoother();
        smoother.Smooth(Key, new SrgbColor(1f / 255f, 1f / 255f, 0f), 1.0, Tick, threshold: 30);

        Assert.Equal(SrgbColor.Black, smoother.Smooth(Key, SrgbColor.Black, 1.0, Tick, threshold: 30));
    }
}
