using Xunit;

namespace Deckle.Core.Tests;

[Trait("Category", "unit")]
public sealed class DpiTests
{
    [Theory]
    [InlineData(96u,  1.0)]
    [InlineData(120u, 1.25)]
    [InlineData(144u, 1.5)]
    [InlineData(240u, 2.5)]
    public void ScaleIsTheDpiOverTheReference(uint dpi, double scale)
    {
        Assert.Equal(scale, Dpi.ScaleOf(dpi));
    }

    [Theory]
    [InlineData(1.0,  64)]
    [InlineData(1.25, 80)]
    [InlineData(1.5,  96)]
    [InlineData(2.5,  160)]
    public void AStepOfTheScaleLandsOnWholePixels(double dpiScale, int pixels)
    {
        const int SixtyFourDips = 64;

        Assert.Equal(pixels, Dpi.ToPixels(SixtyFourDips, dpiScale));
    }

    [Fact]
    public void AHalfPixelRoundsUp()
    {
        Assert.Equal(8, Dpi.ToPixels(5, 1.5));
        Assert.Equal(5, Dpi.ToPixels(3, 1.5));
    }
}
