using Deckle.Viewer.Geometry;
using Xunit;

namespace Deckle.Viewer.Tests;

[Trait("Category", "unit")]
public sealed class WindowFitTests
{
    [Fact]
    public void ALargePictureFillsTheWorkAreaLessItsMarginAndKeepsItsShape()
    {
        (int w, int h) = WindowFit.Fit(6000, 4000, 2560, 1400, 1.0);
        int margin = (int)WindowFit.MarginDip;
        Assert.Equal(1400 - 2 * margin, h);
        Assert.True(w <= 2560 - 2 * margin);
        Assert.Equal(6000.0 / 4000, (double)w / h, 2);
    }

    [Fact]
    public void ASmallPictureKeepsItsOwnSize()
    {
        Assert.Equal((300, 200), WindowFit.Fit(300, 200, 2560, 1400, 1.5));
    }

    [Fact]
    public void TheMarginFollowsTheDisplayScale()
    {
        (uint w, uint h) = WindowFit.Bounds(2000, 1000, 2.0);
        Assert.Equal((uint)(2000 - 4 * WindowFit.MarginDip), w);
        Assert.Equal((uint)(1000 - 4 * WindowFit.MarginDip), h);
    }

    [Theory]
    [InlineData(SizingEdge.Right, 900, 100, 900, 600)]
    [InlineData(SizingEdge.Bottom, 100, 300, 450, 300)]
    [InlineData(SizingEdge.Corner, 900, 300, 900, 600)]
    [InlineData(SizingEdge.Corner, 100, 900, 1350, 900)]
    public void ADraggedEdgeKeepsThePictureShape(SizingEdge edge, int width, int height, int expectedWidth, int expectedHeight)
    {
        Assert.Equal((expectedWidth, expectedHeight), WindowFit.KeepShape(width, height, 1.5, edge));
    }
}
