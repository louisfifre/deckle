using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "unit")]
public sealed class AmbientCaptureCapTests
{
    [Fact]
    public void TheCaptureRateIs60FramesASecond()
        => Assert.Equal(60, AmbientCaptureCap.CaptureHz);
}
