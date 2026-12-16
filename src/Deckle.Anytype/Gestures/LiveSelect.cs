using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record LiveSelect(string Key, string Name, IReadOnlyList<(string Key, string Name)> Options)
{
    const int PageLimit = 100;

    public static async Task<LiveSelect?> FindAsync(
        AnytypeApiClient api, IReadOnlyList<string> keys, string displayName, CancellationToken ct)
    {
        (string Id, string Key, string Name)? byKey = null, byName = null;
        await foreach (JsonObject root in PagedRead.PagesAsync(
            "property_list", (offset, token) => api.ListPropertiesAsync(offset, PageLimit, token), ct).ConfigureAwait(false))
        {
            foreach (JsonNode? node in root["data"]?.AsArray() ?? [])
            {
                if (node is not JsonObject p) continue;
                string id = Str(p, "id"), key = Str(p, "key"), name = Str(p, "name");
                if (id.Length == 0 || key.Length == 0 || Str(p, "format") != "select") continue;

                if (byKey is null && keys.Contains(key, StringComparer.Ordinal)) byKey = (id, key, name);
                else if (byName is null && string.Equals(name.Trim(), displayName, StringComparison.OrdinalIgnoreCase))
                    byName = (id, key, name);
            }
        }

        if ((byKey ?? byName) is not { } found) return null;

        var options = new List<(string, string)>();
        await foreach (JsonObject root in PagedRead.PagesAsync(
            "property_options", (offset, token) => api.ListPropertyTagsAsync(found.Id, offset, PageLimit, token), ct)
            .ConfigureAwait(false))
        {
            foreach (JsonNode? node in root["data"]?.AsArray() ?? [])
                if (node is JsonObject t && Str(t, "key") is { Length: > 0 } key)
                    options.Add((key, Str(t, "name") is { Length: > 0 } name ? name : key));
        }

        return new LiveSelect(found.Key, found.Name.Length > 0 ? found.Name : displayName, options);
    }

    public string? OptionName(string nameOrKey)
    {
        foreach ((string key, string name) in Options)
            if (string.Equals(key, nameOrKey, StringComparison.Ordinal)
                || string.Equals(name, nameOrKey.Trim(), StringComparison.OrdinalIgnoreCase))
                return name;
        return null;
    }

    public string? OptionName(string nameOrKey, string termsProperty)
    {
        if (OptionName(nameOrKey) is { } direct) return direct;

        string? key = PmTerms.Display.OptionKeys
            .Where(k => k.Property == termsProperty)
            .Select(k => k.Option)
            .FirstOrDefault(o => o == nameOrKey || PmTerms.IsOptionName(termsProperty, o, nameOrKey));
        if (key is null) return null;

        foreach (string candidate in PmTerms.OptionNames(termsProperty, key).Prepend(key))
            if (OptionName(candidate) is { } name) return name;
        return null;
    }

    public ArgumentException Unknown(string value, string argument) => new(
        $"Valeur « {value} » inconnue pour « {Name} ». Options : "
        + (Options.Count == 0 ? "aucune" : string.Join(", ", Options.Select(o => o.Name))) + ".",
        argument);

    static string Str(JsonObject o, string name) =>
        o[name] is JsonValue v && v.TryGetValue(out string? s) ? s ?? "" : "";
}
