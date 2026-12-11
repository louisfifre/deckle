using System.Text.Json.Nodes;

namespace Deckle.Browser;

public static class ResourceMerge
{
    public static string Merge(string winning, string other)
    {
        var result = new JsonArray();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? entry in Entries(winning).Concat(Entries(other)))
        {
            if (entry is not JsonObject resource) continue;
            string[] names = Names(resource).ToArray();
            if (names.Length == 0 || names.Any(taken.Contains)) continue;
            foreach (string name in names) taken.Add(name);
            result.Add(resource.DeepClone());
        }
        return result.ToJsonString();
    }

    private static IEnumerable<JsonNode?> Entries(string json)
    {
        try { return JsonNode.Parse(json) is JsonArray array ? array.ToArray() : []; }
        catch (System.Text.Json.JsonException) { return []; }
    }

    private static IEnumerable<string> Names(JsonObject resource)
    {
        if (resource["name"] is JsonValue name && name.TryGetValue(out string? n) && n.Length > 0) yield return n;
        else yield break;
        if (resource["aliases"] is JsonArray aliases)
            foreach (JsonNode? alias in aliases)
                if (alias is JsonValue v && v.TryGetValue(out string? a) && a.Length > 0) yield return a;
    }
}
