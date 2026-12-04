using System.Collections.Immutable;
using Deckle.FolderMap;
using Xunit;

namespace Deckle.Folders.Tests;

// The content bar's sort and filters on the items of the map's list.
[Trait("Category", "unit")]
public sealed class MapItemArrangementTests
{
    private static readonly DateTime Day = new(2026, 1, 1);

    private static MapItem Item(string name, MapItemKind kind = MapItemKind.ContextFile, long? size = 1, int days = 0) =>
        new()
        {
            Id = "src/" + name,
            Name = name,
            Kind = kind,
            Path = @"C:\Code\src\" + name,
            RelativePath = "src/" + name,
            Modified = Day.AddDays(days),
            Loading = MapLoading.NotLoaded,
            Size = size,
        };

    private static FileMark NoMarks(MapItem item) => FileMark.None;

    private static readonly MapItem[] Items =
    [
        Item("b.png", MapItemKind.Script, 300, 2),
        Item("a.md", MapItemKind.ContextFile, 100, 3),
        Item("c.cs", MapItemKind.Script, 200, 1),
        Item("server", MapItemKind.McpServer, null, 4),
    ];

    private static string[] Names(IEnumerable<MapItem> items) => [.. items.Select(i => i.Name)];

    [Theory]
    [InlineData(FileSortKey.Name, false, new[] { "a.md", "b.png", "c.cs", "server" })]
    [InlineData(FileSortKey.Name, true, new[] { "server", "c.cs", "b.png", "a.md" })]
    [InlineData(FileSortKey.Size, false, new[] { "server", "a.md", "c.cs", "b.png" })]
    [InlineData(FileSortKey.Size, true, new[] { "b.png", "c.cs", "a.md", "server" })]
    [InlineData(FileSortKey.Modified, false, new[] { "c.cs", "b.png", "a.md", "server" })]
    [InlineData(FileSortKey.Modified, true, new[] { "server", "a.md", "b.png", "c.cs" })]
    // Documents, Code, Images, then Other for a name with no extension.
    [InlineData(FileSortKey.Type, false, new[] { "a.md", "c.cs", "b.png", "server" })]
    [InlineData(FileSortKey.Type, true, new[] { "server", "b.png", "c.cs", "a.md" })]
    public void SortOrdersTheItemsByTheKeyAndTheDirection(FileSortKey sort, bool descending, string[] expected)
    {
        Assert.Equal(expected, Names(MapItemArrangement.Sort(Items, sort, descending)));
    }

    [Fact]
    public void ItemsOfEqualSizeFallBackOnTheNameAscendingWhateverTheDirection()
    {
        MapItem[] same = [Item("b.md", size: 5), Item("a.md", size: 5), Item("c.md", size: 9)];

        Assert.Equal(["c.md", "a.md", "b.md"], Names(MapItemArrangement.Sort(same, FileSortKey.Size, true)));
    }

    [Fact]
    public void TwoItemsOfOneNameKeepAFixedOrderByTheirPath()
    {
        MapItem inSrc = Item("CLAUDE.md") with { RelativePath = "src/CLAUDE.md", Id = "src/CLAUDE.md" };
        MapItem inRoot = Item("CLAUDE.md") with { RelativePath = "CLAUDE.md", Id = "CLAUDE.md" };

        Assert.Equal(["CLAUDE.md", "src/CLAUDE.md"],
            MapItemArrangement.Sort([inSrc, inRoot], FileSortKey.Name, false).Select(i => i.RelativePath));
    }

    [Fact]
    public void KeepLeavesOutTheHiddenMarksAndTheHiddenFamilies()
    {
        FileMark MarkOf(MapItem i) => i.Name == "a.md" ? FileMark.Delete : i.Name == "c.cs" ? FileMark.Keep : FileMark.None;
        FolderViewOptions options = new()
        {
            HiddenMarks = [FileMark.Delete],
            HiddenFamilies = [MapFileFamily.Images],
        };

        Assert.Equal(["c.cs", "server"], Names(MapItemArrangement.Keep(Items, MarkOf, options)));
        Assert.Equal(2, MapItemArrangement.CountHidden(Items, MarkOf, options));
    }

    [Fact]
    public void KeepWithNothingHiddenKeepsEveryItemInItsOrder()
    {
        Assert.Equal(Names(Items), Names(MapItemArrangement.Keep(Items, NoMarks, new FolderViewOptions())));
        Assert.Equal(0, MapItemArrangement.CountHidden(Items, NoMarks, new FolderViewOptions()));
    }

    [Fact]
    public void SectionsGroupByKindInTheOrderLookedForAndKeepTheOrderTheyCameIn()
    {
        IReadOnlyList<MapItem> sorted = MapItemArrangement.Sort(Items, FileSortKey.Size, true);

        IReadOnlyList<MapSection> sections = MapItemArrangement.Sections(sorted);

        Assert.Equal(MapInventory.KindsLookedFor.Where(k => Items.Any(i => i.Kind == k)), sections.Select(s => s.Kind));
        Assert.Equal(Items.Length, sections.Sum(s => s.Count));
        MapSection scripts = sections.Single(s => s.Kind == MapItemKind.Script);
        Assert.Equal(["b.png", "c.cs"], Names(scripts.Items));
    }

    // ── Grouping by a Labels property (spec, "Giving labels and properties" 4) ──

    private static ItemLabels Labelled(params (string Name, string[] Labels)[] given) =>
        new(["tags"], (path, property) =>
            [.. given.Where(g => property == "tags" && @"C:\Code\src\" + g.Name == path).SelectMany(g => g.Labels)]);

    [Fact]
    public void GroupingByALabelsPropertyGivesOneSectionPerLabelAnItemWithTwoInBothAndThoseWithNoneLast()
    {
        ItemLabels labels = Labelled(("a.md", ["work"]), ("b.png", ["trip", "work"]));
        var options = new FolderViewOptions { Group = FileGrouping.Property, GroupPropertyId = "tags" };
        IReadOnlyList<MapItem> sorted = MapItemArrangement.Sort(Items, FileSortKey.Name, false);

        IReadOnlyList<MapLabelSection> sections =
            MapItemArrangement.LabelSections(sorted, "tags", new LabelView(Items.Select(i => i.Path), options, labels));

        Assert.Equal(["trip", "work", null], sections.Select(s => s.Label));
        Assert.Equal(["b.png"], Names(sections[0].Items));
        Assert.Equal(["a.md", "b.png"], Names(sections[1].Items));
        Assert.Equal(["c.cs", "server"], Names(sections[2].Items));
    }

    [Fact]
    public void GroupingByALabelsPropertyNobodyCarriesGivesTheOneSectionOfThoseWithNone()
    {
        var options = new FolderViewOptions { Group = FileGrouping.Property, GroupPropertyId = "tags" };

        IReadOnlyList<MapLabelSection> sections = MapItemArrangement.LabelSections(
            Items, "tags", new LabelView(Items.Select(i => i.Path), options, ItemLabels.None));

        MapLabelSection only = Assert.Single(sections);
        Assert.Null(only.Label);
        Assert.Equal(Items.Length, only.Items.Count);
    }
}
