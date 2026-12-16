using Deckle.Catalog;
using Xunit;

namespace Deckle.Catalog.Tests;

[Trait("Category", "unit")]
public class MagnitudeGrainIntegerTests
{
    [Theory]
    [InlineData(1, 10)]
    [InlineData(4, 24)]
    public void AShortIntegerRangeGrainsAtOneWhereAPlainRangeWouldGrainAtAFraction(double minimum, double maximum)
    {
        Assert.True(MagnitudeGrain.StepFor(minimum, maximum) < 1);
        Assert.Equal(1, MagnitudeGrain.StepFor(minimum, maximum, integer: true));
    }

    [Fact]
    public void AWideIntegerRangeKeepsItsDerivedGrain()
    {
        Assert.Equal(10, MagnitudeGrain.StepFor(0, 254, integer: true));
    }

    [Fact]
    public void AnIntegerGrainShowsNoDecimals()
    {
        Assert.Equal(0, MagnitudeGrain.DecimalsFor(MagnitudeGrain.StepFor(1, 10, integer: true)));
    }
}
