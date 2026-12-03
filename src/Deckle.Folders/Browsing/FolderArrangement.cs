using System.Collections.Immutable;
using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders;

public enum FileSortKey
{
    Name,
    Type,
    Modified,
    Size,
}

public enum FileGrouping
{
    None,
    Type,
    Mark,
}

// What the bar at the top of the content holds: the sort, the grouping and the
// filters (spec, "Moving among folders" 7). The window keeps one of these for
// its life, so the choices stay from one folder to the next. A filter is kept
// as what it hides: nothing hidden is the default, and a family that appears in
// a later folder is shown.
public sealed record FolderViewOptions
{
    public FileSortKey Sort { get; init; } = FileSortKey.Name;
    public bool Descending { get; init; }
    public FileGrouping Group { get; init; } = FileGrouping.None;
    public ImmutableHashSet<MapFileFamily> HiddenFamilies { get; init; } = [];
    public ImmutableHashSet<FileMark> HiddenMarks { get; init; } = [];
}

public enum FolderSectionKind
{
    // The one section of an ungrouped folder.
    All,
    Folders,
    Family,
    Mark,
}

public sealed record FolderSection(
    FolderSectionKind Kind, MapFileFamily? Family, FileMark? Mark, IReadOnlyList<FolderEntry> Entries);

// The families the folder's files hold (before any filter, so a hidden family
// can be shown again), the sections, and how many files the filters hide.
public sealed record FolderArranged(
    IReadOnlyList<FolderSection> Sections, int Hidden, IReadOnlyList<MapFileFamily> FamiliesPresent)
{
    public IEnumerable<FolderEntry> Entries => Sections.SelectMany(s => s.Entries);
}

// Sorts, filters and groups a folder's entries. Folders stay before files
// whatever the sort, as in File Explorer, and no filter hides a folder: a
// folder is where the person goes next, and it has neither a family nor a
// mark. When the entries are grouped, the folders are a first section of their
// own. Ties always fall back on the name, ascending.
public static class FolderArrangement
{
    public static FolderArranged Arrange(
        IEnumerable<FolderEntry> entries, Func<FolderEntry, FileMark> markOf, FolderViewOptions options)
    {
        FolderEntry[] all = [.. entries];
        FolderEntry[] folders = [.. all.Where(e => e.IsFolder)];
        FolderEntry[] files = [.. all.Where(e => !e.IsFolder)];
        IReadOnlyList<MapFileFamily> present =
            [.. MapFileFamilies.All.Where(f => files.Any(e => MapFileFamilies.Of(e.Name) == f))];

        FolderEntry[] shown =
            [.. files.Where(e => !options.HiddenFamilies.Contains(MapFileFamilies.Of(e.Name))
                              && !options.HiddenMarks.Contains(markOf(e)))];
        int hidden = files.Length - shown.Length;

        List<FolderEntry> sortedFolders = [.. folders];
        sortedFolders.Sort((a, b) => CompareFolders(a, b, options));
        List<FolderEntry> sortedFiles = [.. shown];
        sortedFiles.Sort((a, b) => CompareFiles(a, b, options));

        List<FolderSection> sections = [];
        switch (options.Group)
        {
            case FileGrouping.None:
                sections.Add(new FolderSection(FolderSectionKind.All, null, null, [.. sortedFolders, .. sortedFiles]));
                break;
            case FileGrouping.Type:
                AddFolders(sections, sortedFolders);
                foreach (MapFileFamily family in MapFileFamilies.All)
                    Add(sections, new FolderSection(FolderSectionKind.Family, family, null,
                        [.. sortedFiles.Where(e => MapFileFamilies.Of(e.Name) == family)]));
                break;
            default:
                AddFolders(sections, sortedFolders);
                foreach (FileMark mark in (FileMark[])[FileMark.Keep, FileMark.Delete, FileMark.None])
                    Add(sections, new FolderSection(FolderSectionKind.Mark, null, mark,
                        [.. sortedFiles.Where(e => markOf(e) == mark)]));
                break;
        }
        return new FolderArranged(sections, hidden, present);
    }

    private static void AddFolders(List<FolderSection> sections, List<FolderEntry> folders) =>
        Add(sections, new FolderSection(FolderSectionKind.Folders, null, null, folders));

    private static void Add(List<FolderSection> sections, FolderSection section)
    {
        if (section.Entries.Count > 0) sections.Add(section);
    }

    // A folder has one type: that sort leaves the folders by name. A folder
    // has a size only where something measured it (Sizes hands its entries
    // the measured size): sorted by size, folders with one go by it, and those
    // with none, which is every folder in the file tool, stay by name.
    private static int CompareFolders(FolderEntry a, FolderEntry b, FolderViewOptions options)
    {
        int sign = options.Descending ? -1 : 1;
        return options.Sort switch
        {
            FileSortKey.Name => sign * FolderNameOrder.Comparer.Compare(a.Name, b.Name),
            FileSortKey.Modified => Then(sign * a.Modified.CompareTo(b.Modified), a, b),
            FileSortKey.Size => Then(sign * Nullable.Compare(a.Size, b.Size), a, b),
            _ => FolderNameOrder.Comparer.Compare(a.Name, b.Name),
        };
    }

    private static int CompareFiles(FolderEntry a, FolderEntry b, FolderViewOptions options)
    {
        int sign = options.Descending ? -1 : 1;
        return options.Sort switch
        {
            FileSortKey.Name => sign * FolderNameOrder.Comparer.Compare(a.Name, b.Name),
            FileSortKey.Type => Then(sign * CompareType(a, b), a, b),
            FileSortKey.Modified => Then(sign * a.Modified.CompareTo(b.Modified), a, b),
            _ => Then(sign * Nullable.Compare(a.Size, b.Size), a, b),
        };
    }

    private static int CompareType(FolderEntry a, FolderEntry b)
    {
        int family = MapFileFamilies.Of(a.Name).CompareTo(MapFileFamilies.Of(b.Name));
        return family != 0
            ? family
            : StringComparer.OrdinalIgnoreCase.Compare(Path.GetExtension(a.Name), Path.GetExtension(b.Name));
    }

    private static int Then(int primary, FolderEntry a, FolderEntry b) =>
        primary != 0 ? primary : FolderNameOrder.Comparer.Compare(a.Name, b.Name);
}
