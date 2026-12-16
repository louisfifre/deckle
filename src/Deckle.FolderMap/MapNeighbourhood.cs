using Deckle.Core;

namespace Deckle.FolderMap;

public enum MapLinkDirection
{
    Out,

    In,

    Both,
}

public sealed record MapNeighbour(MapItem Item, MapLinkDirection Direction);

public sealed record MapNeighbourhood(MapItem Centre, IReadOnlyList<MapNeighbour> Shown, int Hidden)
{
    public const int MaxShown = 4;

    public int Total => Shown.Count + Hidden;

    public static MapNeighbourhood Around(MapInventory map, MapItem centre, int maxShown = MaxShown)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxShown);
        var cited = new HashSet<string>(map.LinksFrom(centre).Select(l => l.ToId), StringComparer.OrdinalIgnoreCase);
        var citing = new HashSet<string>(map.LinksTo(centre).Select(l => l.FromId), StringComparer.OrdinalIgnoreCase);

        List<MapNeighbour> all = [.. map.Neighbours(centre)
            .Select(n => new MapNeighbour(n, (cited.Contains(n.Id), citing.Contains(n.Id)) switch
            {
                (true, true) => MapLinkDirection.Both,
                (true, false) => MapLinkDirection.Out,
                _ => MapLinkDirection.In,
            }))
            .OrderBy(n => n.Direction switch { MapLinkDirection.Both => 0, MapLinkDirection.Out => 1, _ => 2 })
            .ThenBy(n => n.Item.Name, FolderNameOrder.Comparer)
            .ThenBy(n => n.Item.RelativePath, StringComparer.Ordinal)];

        return new MapNeighbourhood(centre, all.Take(maxShown).ToList(), Math.Max(0, all.Count - maxShown));
    }
}
