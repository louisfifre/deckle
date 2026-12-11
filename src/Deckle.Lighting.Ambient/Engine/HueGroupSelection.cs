using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

// Only Hue groups typed Entertainment can be streamed to; an ordinary room or zone cannot.
internal static class HueGroupSelection
{
    public const string EntertainmentType = "Entertainment";

    public static IReadOnlyList<HueGroup> EntertainmentAreas(IReadOnlyList<HueGroup> groups)
        => groups
            .Where(g => string.Equals(g.Type, EntertainmentType, StringComparison.OrdinalIgnoreCase))
            .ToArray();

    public static int IndexOf(IReadOnlyList<string> listedIds, string? storedId)
    {
        if (string.IsNullOrEmpty(storedId)) return -1;
        for (int i = 0; i < listedIds.Count; i++)
        {
            if (string.Equals(listedIds[i], storedId, StringComparison.Ordinal)) return i;
        }
        return -1;
    }
}
