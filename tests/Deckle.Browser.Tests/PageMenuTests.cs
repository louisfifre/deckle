using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class PageMenuTests
{
    private static string Shape(PageMenuTarget target) =>
        string.Join(",", PageMenu.For(target).Select(e => e.Command?.ToString() ?? "-"));

    [Fact]
    public void ThePageHasBackReloadSavePageAndPrint() =>
        Assert.Equal("Back,Reload,-,SavePage,Print", Shape(new()));

    [Fact]
    public void BackIsDisabledWhenThereIsNoPageToGoBackTo()
    {
        Assert.False(PageMenu.For(new()).First(e => e.Command == PageMenuCommand.Back).Enabled);
        Assert.True(PageMenu.For(new(CanGoBack: true)).First(e => e.Command == PageMenuCommand.Back).Enabled);
    }

    [Fact]
    public void ALinkOffersANewTabAndItsAddressBeforeThePage() =>
        Assert.Equal("OpenLinkInNewTab,CopyLink,-,Back,Reload,-,SavePage,Print", Shape(new(Link: true)));

    [Fact]
    public void ASelectionOffersCopy() =>
        Assert.Equal("Copy,-,Back,Reload,-,SavePage,Print", Shape(new(Selection: true)));

    [Fact]
    public void AnEditableFieldOffersCutCopyPasteAndSelectAllWithOrWithoutSelection()
    {
        const string expected = "Cut,Copy,Paste,SelectAll,-,Back,Reload,-,SavePage,Print";
        Assert.Equal(expected, Shape(new(Editable: true)));
        Assert.Equal(expected, Shape(new(Editable: true, Selection: true)));
    }

    [Fact]
    public void AnImageOffersCopyAndSave() =>
        Assert.Equal("CopyImage,SaveImage,-,Back,Reload,-,SavePage,Print", Shape(new(Image: true)));

    [Fact]
    public void ALinkedImageOffersTheLinkThenTheImage() =>
        Assert.Equal("OpenLinkInNewTab,CopyLink,CopyImage,SaveImage,-,Back,Reload,-,SavePage,Print", Shape(new(Link: true, Image: true)));

    [Fact]
    public void AVideoHasThePageThenItsOwnEntries() =>
        Assert.Equal("Back,Reload,-,SavePage,Print,-,LoopVideo,ShowVideoControls,SaveVideoFrame,CopyVideoFrame,PictureInPicture",
            Shape(new(Video: true)));

    [Fact]
    public void NoTargetOffersANewWindow()
    {
        foreach (PageMenuCommand command in Enum.GetValues<PageMenuCommand>())
            Assert.DoesNotContain(PageMenu.EngineNames(command), n => n.Equals("openLinkInNewWindow", StringComparison.Ordinal) && command != PageMenuCommand.OpenLinkInNewTab);
        Assert.DoesNotContain(PageMenu.For(new(Link: true, Image: true, Video: true, Editable: true)), e => e.Command.ToString()!.Contains("Window"));
    }

    [Fact]
    public void TheEnginesCommandsHaveNamesAndTheBrowsersHaveNone()
    {
        foreach (PageMenuCommand command in Enum.GetValues<PageMenuCommand>())
            Assert.Equal(PageMenu.IsEngine(command), PageMenu.EngineNames(command).Count > 0);
    }

    [Theory]
    [InlineData(PageMenuCommand.Back, "Alt+Left")]
    [InlineData(PageMenuCommand.Reload, "Ctrl+R")]
    [InlineData(PageMenuCommand.SavePage, "Ctrl+S")]
    [InlineData(PageMenuCommand.Print, "Ctrl+P")]
    [InlineData(PageMenuCommand.Copy, "")]
    public void TheShortcutTextComesFromTheTable(PageMenuCommand command, string expected) =>
        Assert.Equal(expected, PageMenu.ShortcutText(command));

    [Fact]
    public void TidyDropsSeparatorsThatLeadEndOrRepeat()
    {
        PageMenuEntry sep = PageMenuEntry.Separator;
        PageMenuEntry a = new(PageMenuCommand.Back), b = new(PageMenuCommand.Reload);
        Assert.Equal([a, sep, b], PageMenu.Tidy([sep, a, sep, sep, b, sep]));
        Assert.Empty(PageMenu.Tidy([sep, sep]));
    }

    [Fact]
    public void EveryShortcutAnEntryStatesIsInTheTable()
    {
        foreach (PageMenuCommand command in Enum.GetValues<PageMenuCommand>())
            if (PageMenu.ShortcutOf(command) is { } shortcut)
                Assert.Contains(Shortcuts.All, s => s.Command == shortcut);
    }
}
