using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class VideoFrameTests
{
    private static readonly DateTime Time = new(2026, 12, 4, 14, 3, 9);

    [Fact]
    public void TheNameIsTheSiteDomainAndTheTime() =>
        Assert.Equal("example.com 2026-12-04 14-03-09", VideoFrame.FileName(new Uri("https://www.example.com/watch?v=1"), Time));

    [Fact]
    public void APageWithNoDomainGivesTheTimeAlone()
    {
        Assert.Equal("2026-12-04 14-03-09", VideoFrame.FileName(null, Time));
        Assert.Equal("2026-12-04 14-03-09", VideoFrame.FileName(new Uri("about:blank"), Time));
    }

    [Fact]
    public void TheNameHoldsNoCharacterAFileNameRefuses()
    {
        string name = VideoFrame.FileName(new Uri("https://example.com/"), Time);
        Assert.Equal(-1, name.IndexOfAny(Path.GetInvalidFileNameChars()));
    }
}
