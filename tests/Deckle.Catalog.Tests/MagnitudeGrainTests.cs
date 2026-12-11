using System;
using System.Globalization;
using Deckle.Catalog;
using Xunit;

namespace Deckle.Catalog.Tests;

[Trait("Category", "regression")]
public class MagnitudeGrainTests
{
    [Theory]
    [InlineData(0.05, 1.0)]
    [InlineData(-2.0, 2.0)]
    [InlineData(0.0, 30.0)]
    public void SliderPositionOnTheGrainStoresTheExactDecimalValue(double minimum, double maximum)
    {
        double step = MagnitudeGrain.StepFor(minimum, maximum);
        int decimals = MagnitudeGrain.DecimalsFor(step);
        int positions = (int)Math.Round((maximum - minimum) / step);

        for (int k = 0; k <= positions; k++)
        {
            double raw = minimum + k * step;

            double exact = (double)((decimal)minimum + k * (decimal)step);
            double expected = exact == 0 ? 0 : exact;

            double stored = MagnitudeGrain.Snap(raw, decimals);

            Assert.Equal(expected, stored);
            Assert.Equal(
                expected.ToString("R", CultureInfo.InvariantCulture),
                stored.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    [Fact]
    public void ValueTypedFinerThanTheGrainIsStoredAtTheGrain()
    {
        Assert.Equal(0.15, MagnitudeGrain.Snap(0.1534, 2));
    }

    [Fact]
    public void NegativeDustAroundZeroIsStoredAsPlainZero()
    {
        double stored = MagnitudeGrain.Snap(-1e-17, 1);

        Assert.Equal(0.0, stored);
        Assert.False(double.IsNegative(stored));
    }
}
