using Xunit;

namespace Deckle.Folders.Tests;

// What the pane and Home show, in order: each group by name, then the ungrouped folders.
[Trait("Category", "unit")]
public sealed class FolderGroupingTests
{
    private static AddedFolder Folder(string name, string? groupId = null) =>
        new($@"D:\{name}", DateTimeOffset.UnixEpoch, GroupId: groupId);

    private static readonly FolderGroup Work = new("w", "Work");
    private static readonly FolderGroup Family = new("f", "Family");

    [Fact]
    public void GroupsComeByNameThenTheUngroupedFoldersLastEachInTheirOrder()
    {
        AddedFolder[] folders = [Folder("A", "f"), Folder("B"), Folder("C", "w"), Folder("D"), Folder("E", "f")];

        FolderGrouping grouping = FolderGrouping.Of(folders, [Work, Family]);

        Assert.Equal(["B", "D"], grouping.Ungrouped.Select(f => f.Name));
        Assert.Equal(["Family", "Work"], grouping.Groups.Select(g => g.Group.Name));
        Assert.Equal(["A", "E"], grouping.Groups[0].Folders.Select(f => f.Name));
        Assert.Equal(["C"], grouping.Groups[1].Folders.Select(f => f.Name));
    }

    [Fact]
    public void GroupsAreOrderedByNameWithoutRegardToCaseWhateverTheOrderTheyWereMade()
    {
        FolderGroup[] made = [new("1", "zeta"), new("2", "Alpha"), new("3", "beta"), new("4", "Éclair")];

        FolderGrouping grouping = FolderGrouping.Of([], made);

        Assert.Equal(["Alpha", "beta", "Éclair", "zeta"], grouping.Groups.Select(g => g.Group.Name));
    }

    [Fact]
    public void AnEmptyGroupIsListedWithNoFolders()
    {
        FolderGrouping grouping = FolderGrouping.Of([Folder("A")], [Work]);

        GroupedFolders only = Assert.Single(grouping.Groups);
        Assert.Equal(Work, only.Group);
        Assert.Empty(only.Folders);
    }

    [Fact]
    public void AFolderWhoseGroupIsUnknownIsUngrouped()
    {
        FolderGrouping grouping = FolderGrouping.Of([Folder("A", "gone"), Folder("B", "w")], [Work]);

        Assert.Equal(["A"], grouping.Ungrouped.Select(f => f.Name));
        Assert.Equal(["B"], grouping.Groups.Single().Folders.Select(f => f.Name));
    }

    [Fact]
    public void InPaneOrderListsEachGroupsFoldersThenTheUngrouped()
    {
        AddedFolder[] folders = [Folder("A", "f"), Folder("B"), Folder("C", "w"), Folder("D", "f")];

        FolderGrouping grouping = FolderGrouping.Of(folders, [Work, Family]);

        Assert.Equal(["A", "D", "C", "B"], grouping.InPaneOrder.Select(f => f.Name));
    }

    [Fact]
    public void NothingAddedGivesNothingToShow()
    {
        FolderGrouping grouping = FolderGrouping.Of([], []);

        Assert.Empty(grouping.Ungrouped);
        Assert.Empty(grouping.Groups);
        Assert.Empty(grouping.InPaneOrder);
    }
}
