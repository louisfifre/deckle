using Deckle.FolderMap;
using Xunit;

namespace Deckle.Folders.Tests;

// The gallery's sort, filters and grouping, which are the file tool's.
[Trait("Category", "unit")]
public sealed class PhotoArrangementTests
{
    private static readonly DateTime Day = new(2026, 1, 1);

    private static PhotoFile Photo(string name, long size = 1, int days = 0) =>
        new(name, @"C:\Code\Shoot\" + name, size, Day.AddDays(days));

    private static readonly PhotoFile[] Photos =
    [
        Photo("b.jpg", 300, 2), Photo("a.nef", 100, 3), Photo("c.jpg", 200, 1), Photo("d.jpg", 50, 4),
    ];

    private static FileMark MarkOf(PhotoFile p) => p.Name switch
    {
        "a.nef" or "b.jpg" => FileMark.Keep,
        "c.jpg" => FileMark.Delete,
        _ => FileMark.None,
    };

    private static string[] Names(PhotoArranged arranged) => [.. arranged.Photos.Select(p => p.Name)];

    [Theory]
    [InlineData(FileSortKey.Name, false, new[] { "a.nef", "b.jpg", "c.jpg", "d.jpg" })]
    [InlineData(FileSortKey.Name, true, new[] { "d.jpg", "c.jpg", "b.jpg", "a.nef" })]
    [InlineData(FileSortKey.Size, false, new[] { "d.jpg", "a.nef", "c.jpg", "b.jpg" })]
    [InlineData(FileSortKey.Size, true, new[] { "b.jpg", "c.jpg", "a.nef", "d.jpg" })]
    [InlineData(FileSortKey.Modified, false, new[] { "c.jpg", "b.jpg", "a.nef", "d.jpg" })]
    [InlineData(FileSortKey.Modified, true, new[] { "d.jpg", "a.nef", "b.jpg", "c.jpg" })]
    [InlineData(FileSortKey.Type, false, new[] { "b.jpg", "c.jpg", "d.jpg", "a.nef" })]
    public void PhotosAreOrderedByTheBarsSort(FileSortKey sort, bool descending, string[] expected)
    {
        FolderViewOptions options = new() { Sort = sort, Descending = descending };

        Assert.Equal(expected, Names(PhotoArrangement.Arrange(Photos, MarkOf, options)));
    }

    [Fact]
    public void AHiddenMarkLeavesThosePhotosOutAndCountsThemHidden()
    {
        FolderViewOptions options = new() { HiddenMarks = [FileMark.None, FileMark.Delete] };

        PhotoArranged arranged = PhotoArrangement.Arrange(Photos, MarkOf, options);

        Assert.Equal(["a.nef", "b.jpg"], Names(arranged));
        Assert.Equal(2, arranged.Hidden);
    }

    [Fact]
    public void FamiliesPresentAreOfEveryPhotoBeforeAnyFilter()
    {
        FolderViewOptions options = new() { HiddenFamilies = [MapFileFamily.Images] };

        PhotoArranged arranged = PhotoArrangement.Arrange(Photos, MarkOf, options);

        Assert.Equal(["a.nef"], Names(arranged));
        Assert.Equal([MapFileFamily.Images, MapFileFamily.Other], arranged.FamiliesPresent);
    }

    [Fact]
    public void GroupedByMarkTheSectionsHoldTheirPhotosInTheSortOrder()
    {
        FolderViewOptions options = new() { Group = FileGrouping.Mark, Sort = FileSortKey.Size, Descending = true };

        PhotoArranged arranged = PhotoArrangement.Arrange(Photos, MarkOf, options);

        Assert.Equal([FileMark.Keep, FileMark.Delete, FileMark.None], arranged.Sections.Select(s => s.Section.Mark));
        Assert.Equal(["b.jpg", "a.nef"], arranged.Sections[0].Photos.Select(p => p.Name));
        Assert.Equal(["c.jpg"], arranged.Sections[1].Photos.Select(p => p.Name));
    }

    [Fact]
    public void GroupedByTypeEachPhotoIsInTheSectionOfItsFamily()
    {
        FolderViewOptions options = new() { Group = FileGrouping.Type };

        PhotoArranged arranged = PhotoArrangement.Arrange(Photos, MarkOf, options);

        Assert.Equal([MapFileFamily.Images, MapFileFamily.Other], arranged.Sections.Select(s => s.Section.Family));
        Assert.Equal(["b.jpg", "c.jpg", "d.jpg"], arranged.Sections[0].Photos.Select(p => p.Name));
    }

    [Fact]
    public void UngroupedThereIsOneSectionWithEveryShownPhoto()
    {
        PhotoArranged arranged = PhotoArrangement.Arrange(Photos, MarkOf, new FolderViewOptions());

        Assert.Equal(FolderSectionKind.All, Assert.Single(arranged.Sections).Section.Kind);
        Assert.Equal(0, arranged.Hidden);
    }
}
