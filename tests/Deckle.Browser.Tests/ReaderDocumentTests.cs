using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class ReaderDocumentTests
{
    [Fact]
    public void TheTitleIsEscapedWhereverItAppears()
    {
        string html = ReaderDocument.Build("<script>x</script> & \"q\"", null, "<p>text</p>");

        Assert.DoesNotContain("<script>x</script>", html);
        Assert.Equal(2, html.Split("&lt;script&gt;x&lt;/script&gt; &amp; &quot;q&quot;").Length - 1);
    }

    [Fact]
    public void TheContentIsKeptAsItCame()
    {
        string html = ReaderDocument.Build("T", null, "<p>one <a href=\"https://a.test/x\">link</a></p><img src=\"https://a.test/i.png\">");

        Assert.Contains("<p>one <a href=\"https://a.test/x\">link</a></p><img src=\"https://a.test/i.png\">", html);
    }

    [Fact]
    public void TheBylineShowsEscapedWhenThereIsOne()
    {
        string html = ReaderDocument.Build("T", " A <b>writer</b> ", "<p>x</p>");

        Assert.Contains("<p class=\"byline\">A &lt;b&gt;writer&lt;/b&gt;</p>", html);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NoBylineLeavesNoLine(string? byline)
    {
        Assert.DoesNotContain("byline\">", ReaderDocument.Build("T", byline, "<p>x</p>"));
    }

    [Fact]
    public void TheDocumentIsMarkedAndHonoursTheSystemColoursAndTheReadingWidth()
    {
        string html = ReaderDocument.Build("T", null, "<p>x</p>");

        Assert.Contains(ReaderDocument.Marker, html);
        Assert.Contains("Segoe UI Variable Text", html);
        Assert.Contains("max-width: 70ch", html);
        Assert.Contains("line-height: 1.6", html);
        Assert.Contains("color-scheme: light dark", html);
        Assert.Contains("forced-colors: active", html);
    }
}
