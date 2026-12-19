using Deckle.Diagnostics;
using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

internal static class LightPlacementResolver
{
    public static (IReadOnlyList<LightDescriptor> Lights, Dictionary<string, LightZone> Suggestions) Build(
        HueEntertainmentArea area,
        IReadOnlyDictionary<string, bool> reachable)
    {
        var lights = new List<LightDescriptor>(area.LightPlacements.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var placement in area.LightPlacements)
        {
            if (!seen.Add(placement.LightId)) continue;
            bool isReachable = !reachable.TryGetValue(placement.LightId, out var r) || r;
            lights.Add(new LightDescriptor(placement.LightId, placement.Name, isReachable));
        }
        return (lights, SuggestZones(area, seen));
    }

    public static Dictionary<string, LightZone> SuggestZones(
        HueEntertainmentArea area,
        IReadOnlyCollection<string> lightIds)
    {
        var idSet = new HashSet<string>(lightIds, StringComparer.Ordinal);
        var suggestions = new Dictionary<string, LightZone>(StringComparer.Ordinal);
        foreach (var placement in area.LightPlacements)
        {
            if (!idSet.Contains(placement.LightId)) continue;
            suggestions[placement.LightId] = LightZoneSuggester.Suggest(placement);
        }
        return suggestions;
    }

    public static async Task<LightPlacement> ResolveAsync(
        HueBridgeClient bridge,
        string groupId,
        CancellationToken ct = default)
    {
        HueEntertainmentArea? area = null;
        try
        {
            area = await HueLightOutputFactory
                .ResolveEntertainmentAreaAsync(bridge, groupId, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCallFailed("resolve entertainment area", ex);
        }

        if (area is null)
        {
            DeckleAmbientSource.Log.EntertainmentAreaMatched("no_match", "", "", 0);
            DeckleAmbientSource.Log.LightsResolved(groupId, "", 0);
            return new LightPlacement(bridge, [], new Dictionary<string, LightZone>());
        }
        DeckleAmbientSource.Log.EntertainmentAreaMatched("found", area.Id, area.Name, area.LightPlacements.Count);

        var (lights, suggestions) = Build(area, await ReadReachabilityAsync(bridge, groupId, ct).ConfigureAwait(false));
        DeckleAmbientSource.Log.LightsResolved(groupId, area.Name, lights.Count);
        foreach (var placement in area.LightPlacements)
        {
            if (!suggestions.TryGetValue(placement.LightId, out var zone)) continue;
            DeckleAmbientSource.Log.ZoneSuggested(
                placement.LightId, zone.ToString(), area.Name, placement.X, placement.Y, placement.Z);
        }

        return new LightPlacement(bridge, lights, suggestions);
    }

    private static async Task<IReadOnlyDictionary<string, bool>> ReadReachabilityAsync(
        HueBridgeClient bridge, string groupId, CancellationToken ct)
    {
        var reachable = new Dictionary<string, bool>(StringComparer.Ordinal);
        try
        {
            foreach (var light in await bridge.ListLightsInGroupAsync(groupId, ct).ConfigureAwait(false))
                reachable[light.Id] = light.Reachable;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCallFailed("list lights", ex);
        }
        return reachable;
    }

    internal static void LogCallFailed(string op, Exception ex)
    {
        DeckleAmbientSource.Log.LightCallFailed(op, ExceptionTypeName.Of(ex), ex.Message);
    }
}

internal sealed record LightPlacement(
    HueBridgeClient Bridge,
    IReadOnlyList<LightDescriptor> Lights,
    IReadOnlyDictionary<string, LightZone> SuggestedZones);
