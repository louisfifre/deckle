using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class ShortcutsTests
{
    [Fact]
    public void NoTwoCommandsShareAGesture()
    {
        var byGesture = Shortcuts.All.GroupBy(s => s.Gesture).ToList();

        Assert.All(byGesture, g => Assert.Single(g.Select(s => s.Command).Distinct()));
        Assert.All(byGesture, g => Assert.Single(g));
    }

    [Fact]
    public void EveryCommandHasAGesture()
    {
        foreach (ShortcutCommand command in Enum.GetValues<ShortcutCommand>())
            Assert.Contains(Shortcuts.All, s => s.Command == command);
    }

    [Theory]
    [InlineData("T", true, false, false, ShortcutCommand.NewTab)]
    [InlineData("T", true, true, false, ShortcutCommand.ReopenClosedTab)]
    [InlineData("L", true, false, false, ShortcutCommand.FocusAddress)]
    [InlineData("D", false, false, true, ShortcutCommand.FocusAddress)]
    [InlineData("K", true, false, false, ShortcutCommand.FocusAddress)]
    [InlineData("E", true, false, false, ShortcutCommand.FocusAddress)]
    [InlineData("F5", false, false, false, ShortcutCommand.Reload)]
    [InlineData("R", true, false, false, ShortcutCommand.Reload)]
    [InlineData("Left", false, false, true, ShortcutCommand.Back)]
    [InlineData("Tab", true, true, false, ShortcutCommand.PreviousTab)]
    [InlineData("N", true, true, false, ShortcutCommand.PrivateWindow)]
    [InlineData("S", true, false, false, ShortcutCommand.SavePage)]
    [InlineData("C", true, true, false, ShortcutCommand.CopyAddress)]
    [InlineData("S", true, true, false, ShortcutCommand.CapturePage)]
    [InlineData("F11", false, false, false, ShortcutCommand.FullScreen)]
    [InlineData("F9", false, false, false, ShortcutCommand.ReaderView)]
    [InlineData("B", true, false, false, ShortcutCommand.TogglePanel)]
    [InlineData("J", true, false, false, ShortcutCommand.ShowDownloads)]
    [InlineData("H", true, false, false, ShortcutCommand.ShowHistory)]
    [InlineData("D", true, false, false, ShortcutCommand.AddBookmark)]
    [InlineData("O", true, true, false, ShortcutCommand.ShowBookmarks)]
    [InlineData("Q", true, true, false, ShortcutCommand.Quit)]
    [InlineData("F6", false, false, false, ShortcutCommand.NextPane)]
    [InlineData("F6", false, true, false, ShortcutCommand.PreviousPane)]
    [InlineData("Number1", true, false, false, ShortcutCommand.ShowItem1)]
    [InlineData("Number9", true, false, false, ShortcutCommand.ShowItem9)]
    [InlineData("PageUp", true, true, false, ShortcutCommand.MoveTabUp)]
    [InlineData("PageDown", true, true, false, ShortcutCommand.MoveTabDown)]
    public void AGestureFindsItsCommand(string key, bool ctrl, bool shift, bool alt, ShortcutCommand expected) =>
        Assert.Equal(expected, Shortcuts.Find(new KeyGesture(key, ctrl, shift, alt)));

    [Fact]
    public void BookmarkShortcutsAreNotForAppWindows()
    {
        Assert.False(Shortcuts.WorksInApp(ShortcutCommand.AddBookmark));
        Assert.False(Shortcuts.WorksInApp(ShortcutCommand.ShowBookmarks));
    }

    [Fact]
    public void PrintHasItsGesture() =>
        Assert.Equal(ShortcutCommand.Print, Shortcuts.Find(new KeyGesture("P", Ctrl: true)));

    [Fact]
    public void AKeyThatIsNotAShortcutFindsNothing()
    {
        Assert.Null(Shortcuts.Find(new KeyGesture("T")));
        Assert.Null(Shortcuts.Find(new KeyGesture("W", Ctrl: true, Shift: true)));
    }

    [Fact]
    public void CtrlQIsBoundToNothing() =>
        Assert.Null(Shortcuts.Find(new KeyGesture("Q", Ctrl: true)));

    [Fact]
    public void CapturingThePageWorksInAnAppWindowToo() =>
        Assert.True(Shortcuts.WorksInApp(ShortcutCommand.CapturePage));

    [Fact]
    public void TheClosedTabsComeBackMostRecentFirstAndABlankPageIsNotKept()
    {
        var closed = new ClosedTabs();
        closed.Push("https://a.test/", "A");
        closed.Push("about:blank", "");
        closed.Push("https://b.test/", "B");

        Assert.Equal(2, closed.Count);
        Assert.Equal(("https://b.test/", "B"), closed.Pop());
        Assert.Equal(("https://a.test/", "A"), closed.Pop());
        Assert.Null(closed.Pop());
    }

    [Fact]
    public void TheClosedTabsKeepOnlyTheLastOnesBeyondTheirCapacity()
    {
        var closed = new ClosedTabs(2);
        closed.Push("https://a.test/", "A");
        closed.Push("https://b.test/", "B");
        closed.Push("https://c.test/", "C");

        Assert.Equal(2, closed.Count);
        Assert.Equal("https://c.test/", closed.Pop()!.Value.Url);
        Assert.Equal("https://b.test/", closed.Pop()!.Value.Url);
    }
}

[Trait("Category", "unit")]
public sealed class ZoomKeysTests
{
    [Theory]
    [InlineData(0xBB, true, false, true)]
    [InlineData(0xBD, true, false, true)]
    [InlineData(0x30, true, false, true)]
    [InlineData(0x6B, true, false, true)]
    [InlineData(0x6D, true, false, true)]
    [InlineData(0x60, true, false, true)]
    [InlineData(0xBB, false, false, false)]
    [InlineData(0xBB, true, true, false)]
    [InlineData(0x53, true, false, false)]
    [InlineData(0x31, true, false, false)]
    public void OnlyCtrlWithAZoomKeyIsAZoomChord(int virtualKey, bool ctrl, bool alt, bool zoom) =>
        Assert.Equal(zoom, ZoomKeys.IsZoomChord(virtualKey, ctrl, alt));

    [Fact]
    public void NoZoomKeyIsAWindowShortcut()
    {
        var names = new Dictionary<int, string>
        {
            [0xBB] = "187", [0xBD] = "189", [0x30] = "Number0", [0x6B] = "Add", [0x6D] = "Subtract", [0x60] = "NumberPad0",
        };
        foreach (int key in ZoomKeys.VirtualKeys)
            foreach (bool shift in new[] { false, true })
                Assert.Null(Shortcuts.Find(new KeyGesture(names[key], Ctrl: true, Shift: shift)));
    }
}

[Trait("Category", "unit")]
public sealed class TypeToFindTests
{
    [Theory]
    [InlineData('n', true)]
    [InlineData('N', true)]
    [InlineData('7', true)]
    [InlineData('é', true)]
    [InlineData('?', true)]
    [InlineData(' ', false)]
    [InlineData('\r', false)]
    [InlineData('\t', false)]
    [InlineData('\b', false)]
    [InlineData('\u001b', false)]
    public void OnlyAPrintedCharacterStartsASearch(char c, bool starts) =>
        Assert.Equal(starts, TypeToFind.CanStart(c));

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void AltGrTypesAsAPlainKeyDoes(bool ctrl, bool alt, bool typing) =>
        Assert.Equal(typing, TypeToFind.IsTyping(ctrl, alt));
}
