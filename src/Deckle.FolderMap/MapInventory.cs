namespace Deckle.FolderMap;

public enum MapInventoryFailure
{
    None,
    NotFound,
    AccessDenied,
}

public sealed class MapInventory
{
    private readonly Dictionary<string, MapItem> _byId;
    private readonly ILookup<string, MapLink> _from;
    private readonly ILookup<string, MapLink> _to;
    private readonly HashSet<(string, string)> _pairs;

    internal MapInventory(
        string folder,
        IReadOnlyList<MapItem> items,
        IReadOnlyList<MapLink> links,
        IReadOnlyList<MapSkip> skipped,
        bool truncated,
        MapInventoryFailure failure,
        bool stopped = false)
    {
        IsStopped = stopped;
        Folder = folder;
        Items = items;
        Links = links;
        Skipped = skipped;
        IsTruncated = truncated;
        Failure = failure;
        _byId = items.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);
        _from = links.ToLookup(l => l.FromId, StringComparer.OrdinalIgnoreCase);
        _to = links.ToLookup(l => l.ToId, StringComparer.OrdinalIgnoreCase);
        _pairs = [.. links.Select(l => (l.FromId.ToUpperInvariant(), l.ToId.ToUpperInvariant()))];
    }

    public static IReadOnlyList<MapItemKind> KindsLookedFor { get; } = Enum.GetValues<MapItemKind>();

    public string Folder { get; }

    public IReadOnlyList<MapItem> Items { get; }

    public IReadOnlyList<MapLink> Links { get; }

    public IReadOnlyList<MapSkip> Skipped { get; }

    public bool IsTruncated { get; }

    public bool IsStopped { get; }

    public MapInventoryFailure Failure { get; }

    public bool Succeeded => Failure == MapInventoryFailure.None;

    public bool IsEmpty => Succeeded && Items.Count == 0;

    public int EstimatedAlwaysReadTokens => Items.Where(i => i.IsAlwaysRead).Sum(i => i.EstimatedTokens ?? 0);

    public int EstimatedStartupTokens => Items.Sum(i => i.EstimatedStartupTokens ?? 0);

    public static MapInventory Build(string folder, CancellationToken cancellation = default, MapLimits? limits = null) =>
        MapInventoryBuilder.Build(folder, limits ?? MapLimits.Default, cancellation);

    public static MapInventory Read(string folder, IProgress<int>? progress, CancellationToken stop, MapLimits? limits = null) =>
        MapInventoryBuilder.Build(folder, limits ?? MapLimits.Default, stop, progress, keepOnStop: true);

    public MapItem? Find(string id) => _byId.GetValueOrDefault(id);

    public MapItem? FindFile(string fullPath)
    {
        string relative = MapPaths.Relative(Folder, Path.GetFullPath(fullPath));
        return relative.Length == 0 || relative.StartsWith("../", StringComparison.Ordinal)
            ? null
            : _byId.GetValueOrDefault(relative);
    }

    public IReadOnlyList<MapLink> LinksFrom(MapItem item) => [.. _from[item.Id]];

    public IReadOnlyList<MapLink> LinksTo(MapItem item) => [.. _to[item.Id]];

    public bool IsMutual(MapLink link) => _pairs.Contains((link.ToId.ToUpperInvariant(), link.FromId.ToUpperInvariant()));

    public IReadOnlyList<MapItem> Neighbours(MapItem item) =>
        [.. _from[item.Id].Select(l => l.ToId).Concat(_to[item.Id].Select(l => l.FromId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(id => _byId[id])];

    internal static MapInventory Failed(string folder, MapInventoryFailure failure) => new(folder, [], [], [], false, failure);
}
