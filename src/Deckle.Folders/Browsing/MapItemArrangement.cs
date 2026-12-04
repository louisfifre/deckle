using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders;

// What the content bar's sort and filters do to the items of the map's list.
// The map's items are not files of one folder, so they do not go through
// FolderArrangement, but the choices are the same ones (FolderViewOptions) and
// they order the same way: ties fall back on the name, ascending, and the
// type is the file's own (its family, then its extension), as in the file
// tool. An item has the size of its file; a server, which is a few lines of a
// shared file, has none, and goes first when sorted ascending, last when
// descending, as a folder with no measured size does.
public static class MapItemArrangement
{
    public static IReadOnlyList<MapItem> Sort(IEnumerable<MapItem> items, FileSortKey sort, bool descending)
    {
        List<MapItem> sorted = [.. items];
        sorted.Sort((a, b) => Compare(a, b, sort, descending));
        return sorted;
    }

    // The items the bar's file types and marks keep.
    public static IReadOnlyList<MapItem> Keep(
        IEnumerable<MapItem> items, Func<MapItem, FileMark> markOf, FolderViewOptions options,
        ItemLabels? labels = null) =>
        Keep(items, markOf, options, new LabelView(items.Select(i => i.Path), options, labels ?? ItemLabels.None));

    // The same, for a label view built once over the whole inventory: the
    // labels a filter ignores are those no item of the view carries.
    public static IReadOnlyList<MapItem> Keep(
        IEnumerable<MapItem> items, Func<MapItem, FileMark> markOf, FolderViewOptions options, LabelView labels) =>
        [.. items.Where(i => !IsHidden(i, markOf, options, labels))];

    // How many items the bar's file types and marks hide, which its Filter says.
    public static int CountHidden(
        IEnumerable<MapItem> items, Func<MapItem, FileMark> markOf, FolderViewOptions options, LabelView? labels = null) =>
        items.Count(i => IsHidden(i, markOf, options, labels));

    // The sections of the map's list (grouped by type in the bar): one per
    // kind, in the order the map looks for them, the items inside keeping the
    // order they come in. A kind with no item has no section.
    public static IReadOnlyList<MapSection> Sections(IEnumerable<MapItem> sorted)
    {
        ILookup<MapItemKind, MapItem> byKind = sorted.ToLookup(i => i.Kind);
        return [.. MapInventory.KindsLookedFor
            .Where(byKind.Contains)
            .Select(kind => new MapSection(kind, [.. byKind[kind]]))];
    }

    // The sections of the map's list grouped by a Labels property (Tags, or one
    // of the person's own): one per label, an item with two labels in both, the
    // items with none last (null Label). The items keep the order they come in.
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

// One section of the map's list grouped by a label; a null Label is the items with none.
public sealed record MapLabelSection(string? Label, IReadOnlyList<MapItem> Items);
