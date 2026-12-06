using Deckle.Lighting;
using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "unit")]
public sealed class AmbientPushGateTests
{
    private static readonly LightColor Previous = new(10, 10, 10);

    [Fact]
    public void PersistentOutputsDropAnUnchangedColour()
    {
        var decision = AmbientPushGate.Decide(Previous, Previous, requiresContinuousColorUpdates: false);

        Assert.Equal(AmbientPushDecision.Drop, decision);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ContinuousOutputsHoldAnUnchangedColour()
    {
        var decision = AmbientPushGate.Decide(Previous, Previous, requiresContinuousColorUpdates: true);

        Assert.Equal(AmbientPushDecision.HoldPrevious, decision);
    }

    // The change threshold acts before the smoothing (AmbientColorSmoother):
    // the smallest change the colours can carry goes out, far under one byte
    // step, so a fade reaches the lamps on every tick.
    [Theory]
    [Trait("Category", "regression")]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSmallestChangeGoesOut(bool continuous)
    {
        var oneUnitBrighter = LightColor.From16Bit(
            (ushort)(Previous.R16 + 1), Previous.G16, Previous.B16);

        var decision = AmbientPushGate.Decide(oneUnitBrighter, Previous, continuous);

        Assert.Equal(AmbientPushDecision.PushNew, decision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFirstPushAfterStartAlwaysPasses(bool continuous)
    {
        var decision = AmbientPushGate.Decide(Previous, previous: null, continuous);

        Assert.Equal(AmbientPushDecision.PushNew, decision);
    }
}
