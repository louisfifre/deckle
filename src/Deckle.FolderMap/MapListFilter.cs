namespace Deckle.FolderMap;

public sealed record MapListFilter(bool AlwaysReadOnly, IReadOnlySet<MapItemKind> HiddenKinds)
{
    public static MapListFilter All { get; } = new(false, new HashSet<MapItemKind>());

    public IReadOnlySet<MapFileFamily> HiddenFamilies { get; init; } = new HashSet<MapFileFamily>();

    public bool Keeps(MapItem item) =>
        (!AlwaysReadOnly || item.IsAlwaysRead) && !HiddenKinds.Contains(item.Kind) && !HiddenFamilies.Contains(item.Family);

    public IReadOnlyList<MapItem> Apply(IEnumerable<MapItem> items) => [.. items.Where(Keeps)];

    public static int EstimatedTokensOf(IEnumerable<MapItem> shown) => shown.Sum(i => i.EstimatedTokens ?? 0);
}
