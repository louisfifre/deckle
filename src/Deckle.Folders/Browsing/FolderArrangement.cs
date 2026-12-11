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

    Property,
}

public sealed record FolderViewOptions
{
    public FileSortKey Sort { get; init; } = FileSortKey.Name;
    public bool Descending { get; init; }
    public FileGrouping Group { get; init; } = FileGrouping.None;
    public ImmutableHashSet<MapFileFamily> HiddenFamilies { get; init; } = [];
    public ImmutableHashSet<FileMark> HiddenMarks { get; init; } = [];

    public ImmutableDictionary<string, ImmutableHashSet<string>> RequiredLabels { get; init; } =
        ImmutableDictionary<string, ImmutableHashSet<string>>.Empty;

    public string? GroupPropertyId { get; init; }
}

public enum FolderSectionKind
{
    All,
    Folders,
    Family,
    Mark,

    Label,
}

public sealed record FolderSection(
    FolderSectionKind Kind, MapFileFamily? Family, FileMark? Mark, IReadOnlyList<FolderEntry> Entries,
    string? Label = null);

public sealed record FolderArranged(
    IReadOnlyList<FolderSection> Sections, int Hidden, IReadOnlyList<MapFileFamily> FamiliesPresent,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? LabelsPresent = null)
{
    public IEnumerable<FolderEntry> Entries => Sections.SelectMany(s => s.Entries);
}

public static class FolderArrangement
{
    public static FolderArranged Arrange(
        IEnumerable<FolderEntry> entries, Func<FolderEntry, FileMark> markOf, FolderViewOptions options,
        ItemLabels? labels = null)
    {
        labels ??= ItemLabels.None;
        FolderEntry[] all = [.. entries];
        FolderEntry[] folders = [.. all.Where(e => e.IsFolder)];
        FolderEntry[] files = [.. all.Where(e => !e.IsFolder)];
        IReadOnlyList<MapFileFamily> present =
            [.. MapFileFamilies.All.Where(f => files.Any(e => MapFileFamilies.Of(e.Name) == f))];

        var labelView = new LabelView(files.Select(e => e.Path), options, labels);
        FolderEntry[] shown =
            [.. files.Where(e => !options.HiddenFamilies.Contains(MapFileFamilies.Of(e.Name))
                              && !options.HiddenMarks.Contains(markOf(e))
                              && labelView.Keeps(e.Path))];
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
            case FileGrouping.Property:
                AddFolders(sections, sortedFolders);
                foreach ((string? label, IReadOnlyList<FolderEntry> inSection) in
                         LabelGrouping.Group(sortedFiles, e => e.Path, labelView, options.GroupPropertyId ?? ""))
                    Add(sections, new FolderSection(FolderSectionKind.Label, null, null, inSection, label));
                break;
            default:
                AddFolders(sections, sortedFolders);
                foreach (FileMark mark in (FileMark[])[FileMark.Keep, FileMark.Delete, FileMark.None])
                    Add(sections, new FolderSection(FolderSectionKind.Mark, null, mark,
                        [.. sortedFiles.Where(e => markOf(e) == mark)]));
                break;
        }
        return new FolderArranged(sections, hidden, present, labelView.Present);
    }

    private static void AddFolders(List<FolderSection> sections, List<FolderEntry> folders) =>
        Add(sections, new FolderSection(FolderSectionKind.Folders, null, null, folders));

    private static void Add(List<FolderSection> sections, FolderSection section)
    {
        if (section.Entries.Count > 0) sections.Add(section);
    }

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

public static class LabelGrouping
{
    public static IReadOnlyList<(string? Label, IReadOnlyList<T> Items)> Group<T>(
        IEnumerable<T> sorted, Func<T, string> pathOf, LabelView labels, string propertyId)
    {
        var byLabel = new Dictionary<string, List<T>>(StringComparer.Ordinal);
        List<T> unlabelled = [];
        foreach (T item in sorted)
        {
            IReadOnlyList<string> carried = labels.LabelsOf(pathOf(item), propertyId);
            if (carried.Count == 0) unlabelled.Add(item);
            foreach (string label in carried)
            {
                if (!byLabel.TryGetValue(label, out List<T>? list)) byLabel[label] = list = [];
                list.Add(item);
            }
        }
        List<string> order = [.. byLabel.Keys];
        order.Sort(StringComparer.CurrentCultureIgnoreCase);
        List<(string? Label, IReadOnlyList<T> Items)> sections = [.. order.Select(l => ((string?)l, (IReadOnlyList<T>)byLabel[l]))];
        if (unlabelled.Count > 0) sections.Add((null, unlabelled));
        return sections;
    }
}
