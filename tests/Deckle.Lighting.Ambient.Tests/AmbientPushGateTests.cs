using Deckle.Lighting;
using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "unit")]
public sealed class AmbientPushGateTests
{
    private const int Threshold = 6;

    private static readonly LightColor Previous = new(10, 10, 10);

    [Fact]
    public void PersistentOutputsStillDropChangesUnderTheThreshold()
    {
        var decision = AmbientPushGate.Decide(
            new LightColor(11, 10, 10),
            Previous,
            Threshold,
            requiresContinuousColorUpdates: false);

        Assert.Equal(AmbientPushDecision.Drop, decision);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ContinuousOutputsHoldThePreviousColourUnderTheThreshold()
    {
        var decision = AmbientPushGate.Decide(
            new LightColor(12, 11, 10),
            Previous,
            Threshold,
            requiresContinuousColorUpdates: true);

        Assert.Equal(AmbientPushDecision.HoldPrevious, decision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangesAtTheThresholdPushTheNewColour(bool continuous)
    {
        var decision = AmbientPushGate.Decide(
            new LightColor(10 + Threshold, 10, 10),
            Previous,
            Threshold,
            continuous);

        Assert.Equal(AmbientPushDecision.PushNew, decision);
    }

    // The threshold counts byte steps whatever the depth of the colours: a
    // change one 16-bit unit short of the threshold is still under it.
    [Fact]
    public void AChangeJustUnderTheThresholdInByteStepsIsHeld()
    {
        var justUnder = LightColor.From16Bit(
            (ushort)(Previous.R16 + Threshold * 257 - 1), Previous.G16, Previous.B16);

        var decision = AmbientPushGate.Decide(
            justUnder,
            Previous,
            Threshold,
            requiresContinuousColorUpdates: true);

        Assert.Equal(AmbientPushDecision.HoldPrevious, decision);
    }

    // The person sets the threshold to 0 to see a slow fade without steps:
    // the smallest change the colours can carry goes out, far under one
    // byte step.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AThresholdOfZeroFollowsTheSmallestChange(bool continuous)
    {
        var oneUnitBrighter = LightColor.From16Bit(
            (ushort)(Previous.R16 + 1), Previous.G16, Previous.B16);

        var decision = AmbientPushGate.Decide(
            oneUnitBrighter,
            Previous,
            threshold: 0,
            continuous);

        Assert.Equal(AmbientPushDecision.PushNew, decision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnExactBlackTargetAlwaysPasses(bool continuous)
    {
        var decision = AmbientPushGate.Decide(
            LightColor.Black,
            new LightColor(1, 1, 0),
            threshold: 50,
            continuous);

        Assert.Equal(AmbientPushDecision.PushNew, decision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFirstPushAfterStartAlwaysPasses(bool continuous)
    {
        var decision = AmbientPushGate.Decide(
            new LightColor(10, 10, 10),
            previous: null,
            Threshold,
            continuous);

        Assert.Equal(AmbientPushDecision.PushNew, decision);
    }
}
