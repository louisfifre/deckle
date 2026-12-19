using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders;

public static class MapItemArrangement
{
    public static IReadOnlyList<MapItem> Sort(IEnumerable<MapItem> items, FileSortKey sort, bool descending)
    {
        List<MapItem> sorted = [.. items];
        sorted.Sort((a, b) => Compare(a, b, sort, descending));
        return sorted;
    }

    public static IReadOnlyList<MapItem> Keep(
        IEnumerable<MapItem> items, Func<MapItem, FileMark> markOf, FolderViewOptions options,
        ItemLabels? labels = null) =>
        Keep(items, markOf, options, new LabelView(items.Select(i => i.Path), options, labels ?? ItemLabels.None));

    public static IReadOnlyList<MapItem> Keep(
        IEnumerable<MapItem> items, Func<MapItem, FileMark> markOf, FolderViewOptions options, LabelView labels) =>
        [.. items.Where(i => !IsHidden(i, markOf, options, labels))];

    public static int CountHidden(
        IEnumerable<MapItem> items, Func<MapItem, FileMark> markOf, FolderViewOptions options, LabelView? labels = null) =>
        items.Count(i => IsHidden(i, markOf, options, labels));

    public static IReadOnlyList<MapSection> Sections(IEnumerable<MapItem> sorted)
    {
        ILookup<MapItemKind, MapItem> byKind = sorted.ToLookup(i => i.Kind);
        return [.. MapInventory.KindsLookedFor
            .Where(byKind.Contains)
            .Select(kind => new MapSection(kind, [.. byKind[kind]]))];
    }

    public static IReadOnlyList<MapLabelSection> LabelSections(
        IEnumerable<MapItem> sorted, string propertyId, LabelView labels) =>
        [.. LabelGrouping.Group(sorted, i => i.Path, labels, propertyId).Select(s => new MapLabelSection(s.Label, s.Items))];

    private static bool IsHidden(MapItem item, Func<MapItem, FileMark> markOf, FolderViewOptions options, LabelView? labels) =>
        options.HiddenFamilies.Contains(item.Family) || options.HiddenMarks.Contains(markOf(item))
        || (labels is not null && !labels.Keeps(item.Path));

    private static int Compare(MapItem a, MapItem b, FileSortKey sort, bool descending)
    {
        int primary = sort switch
        {
            FileSortKey.Name => FolderNameOrder.Comparer.Compare(a.Name, b.Name),
            FileSortKey.Type => CompareType(a, b),
            FileSortKey.Modified => a.Modified.CompareTo(b.Modified),
            _ => Nullable.Compare(a.Size, b.Size),
        };
        if (primary != 0) return descending ? -primary : primary;
        int name = FolderNameOrder.Comparer.Compare(a.Name, b.Name);
        if (name != 0) return name;
        int path = string.CompareOrdinal(a.RelativePath, b.RelativePath);
        return path != 0 ? path : string.CompareOrdinal(a.Id, b.Id);
    }

    private static int CompareType(MapItem a, MapItem b)
    {
        int family = a.Family.CompareTo(b.Family);
        return family != 0
            ? family
            : StringComparer.OrdinalIgnoreCase.Compare(Path.GetExtension(a.Path), Path.GetExtension(b.Path));
    }
}

public sealed record MapLabelSection(string? Label, IReadOnlyList<MapItem> Items);
