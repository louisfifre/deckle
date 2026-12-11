using Deckle.Core;

namespace Deckle.FolderMap;

public static class MapListOrder
{
    public static IReadOnlyList<MapItem> Flat(IEnumerable<MapItem> shown) =>
        [.. ByName(shown)];

    public static IReadOnlyList<MapSection> Sections(IEnumerable<MapItem> shown)
    {
        ILookup<MapItemKind, MapItem> byKind = shown.ToLookup(i => i.Kind);
        return [.. MapInventory.KindsLookedFor
            .Where(byKind.Contains)
            .Select(kind => new MapSection(kind, [.. ByName(byKind[kind])]))];
    }

    private static IEnumerable<MapItem> ByName(IEnumerable<MapItem> items) =>
        items.OrderBy(i => i.Name, FolderNameOrder.Comparer).ThenBy(i => i.RelativePath, StringComparer.Ordinal);
}
