namespace Deckle.Lighting.Ambient;

internal static class LightZoneAssignment
{
    public static LightZone Resolve(
        string lightId,
        IReadOnlyDictionary<string, LightZone>? stored,
        IReadOnlyDictionary<string, LightZone>? suggested)
    {
        if (stored is not null && stored.TryGetValue(lightId, out var picked)) return picked;
        if (suggested is not null && suggested.TryGetValue(lightId, out var placed)) return placed;
        return LightZone.None;
    }

    public static Dictionary<string, LightZone> ResolveAll(
        IEnumerable<string> lightIds,
        IReadOnlyDictionary<string, LightZone>? stored,
        IReadOnlyDictionary<string, LightZone>? suggested)
    {
        var zones = new Dictionary<string, LightZone>(StringComparer.Ordinal);
        foreach (string id in lightIds)
            zones[id] = Resolve(id, stored, suggested);
        return zones;
    }
}
