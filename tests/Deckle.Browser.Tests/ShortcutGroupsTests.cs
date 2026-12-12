using Deckle.Browser;
using Xunit;

namespace Deckle.Browser.Tests;

public class ShortcutGroupsTests
{
    private static List<ShortcutRow> Rows() => [.. ShortcutGroups.Build().SelectMany(g => g.Rows)];

    [Fact]
    public void EveryCommandOfTheTableLandsInExactlyOneGroup()
    {
        foreach (ShortcutCommand command in Shortcuts.All.Select(s => s.Command).Distinct())
        {
            int groups = ShortcutGroups.Build().Count(g => g.Rows.Any(r => r.Commands.Contains(command)));
            Assert.True(groups == 1, $"{command} lands in {groups} groups");
            Assert.Equal(1, Rows().Count(r => r.Commands.Contains(command)));
        }
    }

    [Fact]
    public void EveryShortcutCommandIsInTheTable()
    {
        foreach (ShortcutCommand command in Enum.GetValues<ShortcutCommand>())
            Assert.Contains(Shortcuts.All, s => s.Command == command);
    }

    [Fact]
    public void TheGroupsFollowTheOrderOfTheSettings()
    {
        Assert.Equal([ShortcutGroup.TabsAndSites, ShortcutGroup.Page, ShortcutGroup.Window], ShortcutGroups.Build().Select(g => g.Group));
    }

    [Fact]
    public void AnAddressFieldRowListsEveryKeyOfTheCommand()
    {
        ShortcutRow row = Rows().Single(r => r.Commands.Contains(ShortcutCommand.FocusAddress));
        Assert.Contains(row.Chords, c => c.SequenceEqual(["Ctrl", "K"]));
        Assert.Contains(row.Chords, c => c.SequenceEqual(["Alt", "D"]));
        Assert.Equal(Shortcuts.All.Count(s => s.Command == ShortcutCommand.FocusAddress), row.Chords.Count);
    }

    [Fact]
    public void QuitIsInTheWindowGroupAsCtrlShiftQ()
    {
        ShortcutRow row = ShortcutGroups.Build().Single(g => g.Group == ShortcutGroup.Window).Rows.Single(r => r.Commands.Contains(ShortcutCommand.Quit));
        Assert.Equal(["Ctrl", "Shift", "Q"], row.Chords.Single());
    }

    [Fact]
    public void TheNineItemsShareOneRow()
    {
        ShortcutRow row = Rows().Single(r => r.Action == "ShowItems");
        Assert.Equal(9, row.Commands.Count);
        Assert.Equal(["Ctrl", "1–9"], row.Chords.Single());
    }

    [Fact]
    public void TheZoomKeysAreListedInThePageGroup()
    {
        IReadOnlyList<ShortcutRow> page = ShortcutGroups.Build().Single(g => g.Group == ShortcutGroup.Page).Rows;
        Assert.Contains(page, r => r.Action == "ZoomIn" && r.Chords.Single().SequenceEqual(["Ctrl", "+"]));
        Assert.Contains(page, r => r.Action == "ZoomOut");
        Assert.Contains(page, r => r.Action == "ZoomReset");
    }

    [Fact]
    public void ACommandAddedToTheTableWithoutAPlaceIsNotListed()
    {
        var table = new List<(KeyGesture, ShortcutCommand)> { (new KeyGesture("T", Ctrl: true), ShortcutCommand.NewTab) };
        Assert.Single(ShortcutGroups.Build(table).SelectMany(g => g.Rows), r => r.Commands.Count > 0);
    }

    [Theory]
    [InlineData("PageUp", "Page up")]
    [InlineData("Number5", "5")]
    [InlineData("F6", "F6")]
    public void KeysAreNamedAsCaps(string key, string label)
    {
        Assert.Equal(label, ShortcutGroups.Parts(new KeyGesture(key))[^1]);
    }
}
