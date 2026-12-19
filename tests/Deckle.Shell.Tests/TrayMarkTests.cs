using Xunit;

namespace Deckle.Shell.Tests;

[Trait("Category", "unit")]
public sealed class TrayMarkTests
{
    [Theory]
    [InlineData(false, false, MarkState.Rest)]
    [InlineData(true,  false, MarkState.Recording)]
    [InlineData(false, true,  MarkState.Rewriting)]
    public void TheMarkFollowsTheWorkInProgress(bool recording, bool rewriting, MarkState expected)
        => Assert.Equal(expected, TrayIconManager.MarkFor(recording, rewriting));

    [Fact]
    public void AnOpenMicrophoneShowsOverARewriteThatOverlapsIt()
        => Assert.Equal(MarkState.Recording, TrayIconManager.MarkFor(recording: true, rewriting: true));

    [Fact]
    public void TheRewritingMarkStaysUntilTheLastRunningRewriteEnds()
    {
        var tray = new TrayIconManager("Deckle");

        tray.RewriteBegan();
        tray.RewriteBegan();
        tray.RewriteEnded();
        Assert.Equal(MarkState.Rewriting, tray.Mark);

        tray.RewriteEnded();
        Assert.Equal(MarkState.Rest, tray.Mark);
    }
}
