namespace Deckle.FolderMap;

// The boxes above the map's list (12.8b, 12.8c): "Toujours lu par un LLM"
// keeps only what every session loads, and one box per kind keeps or hides
// that kind. A box per file family does the same by the type of the file
// (spec, "Picturing what a folder holds" 5). The filters combine: an item is
// kept when every one keeps it. With every box at its default, every item is kept.
public sealed record MapListFilter(bool AlwaysReadOnly, IReadOnlySet<MapItemKind> HiddenKinds)
{
    public static MapListFilter All { get; } = new(false, new HashSet<MapItemKind>());

    // The families whose files the list leaves out.
    public IReadOnlySet<MapFileFamily> HiddenFamilies { get; init; } = new HashSet<MapFileFamily>();

    public bool Keeps(MapItem item) =>
        (!AlwaysReadOnly || item.IsAlwaysRead) && !HiddenKinds.Contains(item.Kind) && !HiddenFamilies.Contains(item.Family);

    public IReadOnlyList<MapItem> Apply(IEnumerable<MapItem> items) => [.. items.Where(Keeps)];

    // The total row under the list (12.8c): the tokens of the rows shown, so
    // the figure always matches what the person reads above it.
    public static int EstimatedTokensOf(IEnumerable<MapItem> shown) => shown.Sum(i => i.EstimatedTokens ?? 0);
}
