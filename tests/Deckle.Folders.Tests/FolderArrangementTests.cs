using System.Collections.Immutable;
using Deckle.FolderMap;
using Xunit;

namespace Deckle.Folders.Tests;

// The sort, the filters and the grouping of the bar at the top of the content.
[Trait("Category", "unit")]
public sealed class FolderArrangementTests
{
    private static readonly DateTime Day = new(2026, 1, 1);

    private static FolderEntry File(string name, long size = 1, int days = 0) =>
        new(name, @"C:\Code\" + name, false, size, Day.AddDays(days));

    private static FolderEntry Dir(string name, int days = 0) =>
        new(name, @"C:\Code\" + name, true, null, Day.AddDays(days));

    private static FileMark NoMarks(FolderEntry e) => FileMark.None;

    private static FolderArranged Arrange(FolderEntry[] entries, FolderViewOptions? options = null,
        Func<FolderEntry, FileMark>? marks = null) =>
        FolderArrangement.Arrange(entries, marks ?? NoMarks, options ?? new FolderViewOptions());

    private static readonly FolderEntry[] Mixed =
    [
        File("b.png", 300, 2), Dir("zeta", 1), File("a.txt", 100, 3), Dir("alpha", 5), File("c.cs", 200, 1),
    ];

    [Fact]
    public void ByDefaultFoldersComeFirstThenFilesByName()
    {
        Assert.Equal(["alpha", "zeta", "a.txt", "b.png", "c.cs"], Arrange(Mixed).Entries.Select(e => e.Name));
    }

    [Theory]
    [InlineData(FileSortKey.Name, false, new[] { "alpha", "zeta", "a.txt", "b.png", "c.cs" })]
    [InlineData(FileSortKey.Name, true, new[] { "zeta", "alpha", "c.cs", "b.png", "a.txt" })]
    [InlineData(FileSortKey.Size, false, new[] { "alpha", "zeta", "a.txt", "c.cs", "b.png" })]
    [InlineData(FileSortKey.Size, true, new[] { "alpha", "zeta", "b.png", "c.cs", "a.txt" })]
    [InlineData(FileSortKey.Modified, false, new[] { "zeta", "alpha", "c.cs", "b.png", "a.txt" })]
    [InlineData(FileSortKey.Modified, true, new[] { "alpha", "zeta", "a.txt", "b.png", "c.cs" })]
    public void FoldersStayBeforeFilesWhateverTheSort(FileSortKey sort, bool descending, string[] expected)
    {
        FolderViewOptions options = new() { Sort = sort, Descending = descending };

        Assert.Equal(expected, Arrange(Mixed, options).Entries.Select(e => e.Name));
    }

    [Theory]
    [InlineData(false, new[] { "small", "big", "unmeasured" })]
    [InlineData(true, new[] { "big", "small", "unmeasured" })]
    public void FoldersWithAMeasuredSizeSortBySizeAndTheOthersFallBackOnTheName(bool descending, string[] expected)
    {
        FolderEntry[] folders =
        [
            Dir("big") with { Size = 900 }, Dir("small") with { Size = 5 }, Dir("unmeasured"),
        ];
        FolderViewOptions options = new() { Sort = FileSortKey.Size, Descending = descending };

        // A folder without a size sorts as the smallest, ascending, and last, descending.
        string[] order = [.. Arrange(folders, options).Entries.Select(e => e.Name)];

        Assert.Equal(descending ? expected : ["unmeasured", .. expected[..2]], order);
    }

    [Fact]
    public void TypeSortsByFamilyThenExtensionThenName()
    {
        FolderEntry[] entries = [File("z.png"), File("b.txt"), File("a.cs"), File("a.md"), File("a.jpg"), File("b.jpg"), File("noext")];
        FolderViewOptions options = new() { Sort = FileSortKey.Type };

        // Documents (md, txt), Code (cs), Images (jpg, png), Other.
        Assert.Equal(["a.md", "b.txt", "a.cs", "a.jpg", "b.jpg", "z.png", "noext"],
            Arrange(entries, options).Entries.Select(e => e.Name));
    }

    [Fact]
    public void TypeDescendingReversesTheFamiliesButKeepsTiesByName()
    {
        FolderEntry[] entries = [File("b.jpg"), File("a.jpg"), File("a.md")];
        FolderViewOptions options = new() { Sort = FileSortKey.Type, Descending = true };

        Assert.Equal(["a.jpg", "b.jpg", "a.md"], Arrange(entries, options).Entries.Select(e => e.Name));
    }

    [Fact]
    public void AFamilyFilterHidesItsFilesAndCountsThem()
    {
        FolderViewOptions options = new() { HiddenFamilies = [MapFileFamily.Images] };

        FolderArranged arranged = Arrange(Mixed, options);

        Assert.Equal(["alpha", "zeta", "a.txt", "c.cs"], arranged.Entries.Select(e => e.Name));
        Assert.Equal(1, arranged.Hidden);
    }

    [Fact]
    public void OnlyTheFamiliesTheFolderHoldsAreOffered()
    {
        FolderViewOptions options = new() { HiddenFamilies = [MapFileFamily.Images] };

        Assert.Equal([MapFileFamily.Documents, MapFileFamily.Code, MapFileFamily.Images],
            Arrange(Mixed, options).FamiliesPresent);
    }

    [Fact]
    public void FiltersCombine()
    {
        Dictionary<string, FileMark> marked = new() { ["a.txt"] = FileMark.Keep, ["b.png"] = FileMark.Keep, ["c.cs"] = FileMark.Delete };
        FolderViewOptions options = new()
        {
            HiddenFamilies = [MapFileFamily.Images],
            HiddenMarks = [FileMark.Delete, FileMark.None],
        };

        FolderArranged arranged = Arrange(Mixed, options, e => marked.GetValueOrDefault(e.Name));

        Assert.Equal(["alpha", "zeta", "a.txt"], arranged.Entries.Select(e => e.Name));
        Assert.Equal(2, arranged.Hidden);
    }

    [Fact]
    public void AMarkFilterCanKeepOnlyUnmarkedFiles()
    {
        FolderViewOptions options = new() { HiddenMarks = [FileMark.Keep, FileMark.Delete] };

        FolderArranged arranged = Arrange(Mixed, options, e => e.Name == "a.txt" ? FileMark.Keep : FileMark.None);

        Assert.Equal(["alpha", "zeta", "b.png", "c.cs"], arranged.Entries.Select(e => e.Name));
        Assert.Equal(1, arranged.Hidden);
    }

    [Fact]
    public void NoGroupingIsOneSection()
    {
        FolderSection only = Assert.Single(Arrange(Mixed).Sections);

        Assert.Equal(FolderSectionKind.All, only.Kind);
    }

    [Fact]
    public void GroupingByTypeMakesOneSectionPerFamilyAfterTheFolders()
    {
        FolderViewOptions options = new() { Group = FileGrouping.Type, Sort = FileSortKey.Size, Descending = true };

        FolderArranged arranged = Arrange([.. Mixed, File("d.png", 400)], options);

        Assert.Equal(
            [FolderSectionKind.Folders, FolderSectionKind.Family, FolderSectionKind.Family, FolderSectionKind.Family],
            arranged.Sections.Select(s => s.Kind));
        Assert.Equal([null, MapFileFamily.Documents, MapFileFamily.Code, MapFileFamily.Images],
            arranged.Sections.Select(s => s.Family));
        Assert.Equal(["d.png", "b.png"], arranged.Sections[3].Entries.Select(e => e.Name));
    }

    [Fact]
    public void GroupingByMarkListsKeepThenDeleteThenALastNoMarkSection()
    {
        Dictionary<string, FileMark> marked = new() { ["c.cs"] = FileMark.Delete, ["a.txt"] = FileMark.Keep };
        FolderViewOptions options = new() { Group = FileGrouping.Mark };

        FolderArranged arranged = Arrange(Mixed, options, e => marked.GetValueOrDefault(e.Name));

        Assert.Equal([null, FileMark.Keep, FileMark.Delete, FileMark.None], arranged.Sections.Select(s => s.Mark));
        Assert.Equal(["b.png"], arranged.Sections[3].Entries.Select(e => e.Name));
    }

    [Fact]
    public void AnEmptySectionIsLeftOut()
    {
        FolderViewOptions options = new() { Group = FileGrouping.Mark };

        FolderArranged arranged = Arrange([File("a.txt")], options);

        FolderSection only = Assert.Single(arranged.Sections);
        Assert.Equal(FileMark.None, only.Mark);
    }

    [Fact]
    public void ASectionHoldsOnlyTheFilesTheFiltersLeave()
    {
        FolderViewOptions options = new() { Group = FileGrouping.Type, HiddenFamilies = [MapFileFamily.Code] };

        FolderArranged arranged = Arrange(Mixed, options);

        Assert.DoesNotContain(arranged.Sections, s => s.Family == MapFileFamily.Code);
    }

    // ── Labels: filtering and grouping by a property ──────────────────────

    private const string Tags = "tags";
    private const string Genre = "p-genre";

    // The labels each file carries: path of Mixed's file → property → labels.
    private static ItemLabels LabelsOf(params (string Name, string Property, string[] Labels)[] given) =>
        new([Tags, Genre], (path, property) =>
            [.. given.Where(g => g.Property == property && @"C:\Code\" + g.Name == path).SelectMany(g => g.Labels)]);

    private static readonly ItemLabels Tagged = LabelsOf(
        ("a.txt", Tags, ["work"]), ("b.png", Tags, ["trip", "work"]), ("b.png", Genre, ["photo"]));

    private static FolderArranged ArrangeLabelled(FolderViewOptions options) =>
        FolderArrangement.Arrange(Mixed, NoMarks, options, Tagged);

    [Fact]
    public void GroupingByTagsMakesOneSectionPerLabelAnItemWithTwoInBothAndALastSectionForNone()
    {
        FolderViewOptions options = new() { Group = FileGrouping.Property, GroupPropertyId = Tags };

        FolderArranged arranged = ArrangeLabelled(options);

        Assert.Equal(["alpha", "zeta"], arranged.Sections[0].Entries.Select(e => e.Name));
        Assert.Equal(["trip", "work", null], arranged.Sections.Skip(1).Select(s => s.Label));
        Assert.Equal(["b.png"], arranged.Sections[1].Entries.Select(e => e.Name));
        Assert.Equal(["a.txt", "b.png"], arranged.Sections[2].Entries.Select(e => e.Name));
        Assert.Equal(["c.cs"], arranged.Sections[3].Entries.Select(e => e.Name));
        Assert.All(arranged.Sections.Skip(1), s => Assert.Equal(FolderSectionKind.Label, s.Kind));
    }

    [Fact]
    public void GroupingByAnotherPropertyUsesThatPropertysLabels()
    {
        FolderViewOptions options = new() { Group = FileGrouping.Property, GroupPropertyId = Genre };

        FolderArranged arranged = ArrangeLabelled(options);

        Assert.Equal(["photo", null], arranged.Sections.Skip(1).Select(s => s.Label));
        Assert.Equal(["a.txt", "c.cs"], arranged.Sections[2].Entries.Select(e => e.Name));
    }

    [Fact]
    public void LabelsAreOfferedPerPropertyAmongTheFilesInAlphabeticalOrder()
    {
        FolderArranged arranged = ArrangeLabelled(new FolderViewOptions());

        Assert.Equal(["trip", "work"], arranged.LabelsPresent![Tags]);
        Assert.Equal(["photo"], arranged.LabelsPresent[Genre]);
    }

    [Fact]
    public void APropertyWithNoLabelAmongTheFilesIsNotOffered()
    {
        FolderArranged arranged = FolderArrangement.Arrange(Mixed, NoMarks, new FolderViewOptions(), LabelsOf());

        Assert.Empty(arranged.LabelsPresent!);
    }

    [Fact]
    public void FilteringByOneTagKeepsTheFilesThatCarryItAndCountsTheOthersHidden()
    {
        FolderViewOptions options = new()
        {
            RequiredLabels = System.Collections.Immutable.ImmutableDictionary<string, System.Collections.Immutable.ImmutableHashSet<string>>.Empty
                .Add(Tags, ["trip"]),
        };

        FolderArranged arranged = ArrangeLabelled(options);

        Assert.Equal(["alpha", "zeta", "b.png"], arranged.Entries.Select(e => e.Name));
        Assert.Equal(2, arranged.Hidden);
    }

    [Fact]
    public void TwoLabelsOfOnePropertyAreOrAndTwoPropertiesAreAnd()
    {
        var empty = System.Collections.Immutable.ImmutableDictionary<string, System.Collections.Immutable.ImmutableHashSet<string>>.Empty;

        FolderArranged either = ArrangeLabelled(new FolderViewOptions { RequiredLabels = empty.Add(Tags, ["trip", "work"]) });
        FolderArranged both = ArrangeLabelled(new FolderViewOptions { RequiredLabels = empty.Add(Tags, ["work"]).Add(Genre, ["photo"]) });

        Assert.Equal(["a.txt", "b.png"], either.Entries.Where(e => !e.IsFolder).Select(e => e.Name));
        Assert.Equal(["b.png"], both.Entries.Where(e => !e.IsFolder).Select(e => e.Name));
    }

    [Fact]
    public void ALabelTickedThatNoFileOfTheViewCarriesFiltersNothing()
    {
        var chosen = System.Collections.Immutable.ImmutableDictionary<string, System.Collections.Immutable.ImmutableHashSet<string>>.Empty
            .Add(Tags, ["elsewhere"]);

        FolderArranged arranged = ArrangeLabelled(new FolderViewOptions { RequiredLabels = chosen });

        Assert.Equal(0, arranged.Hidden);
        Assert.Equal(Mixed.Length, arranged.Entries.Count());
    }

    [Fact]
    public void ALabelFilterAndAGroupingWorkTogether()
    {
        var chosen = System.Collections.Immutable.ImmutableDictionary<string, System.Collections.Immutable.ImmutableHashSet<string>>.Empty
            .Add(Tags, ["trip"]);
        FolderViewOptions options = new() { Group = FileGrouping.Property, GroupPropertyId = Tags, RequiredLabels = chosen };

        FolderArranged arranged = ArrangeLabelled(options);

        Assert.Equal(["trip", "work"], arranged.Sections.Skip(1).Select(s => s.Label));
        Assert.Equal(["b.png"], arranged.Sections[2].Entries.Select(e => e.Name));
    }
}
