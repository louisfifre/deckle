using System.Text.Json.Nodes;
using Deckle.Anytype;

namespace Deckle.Anytype;

public sealed class LiveTagResolver(AnytypeApiClient api)
{
    const int PageLimit = 100;

    readonly AnytypeApiClient _api = api;

    Dictionary<string, string>? _propertyIds;

    public async Task<string> ResolveAsync(string propKey, string nameOrKey, CancellationToken ct = default)
    {
        string propertyId = await ResolvePropertyIdAsync(propKey, ct).ConfigureAwait(false);
        IReadOnlyList<(string Key, string Name)> options =
            await ListOptionsAsync(propertyId, ct).ConfigureAwait(false);

        foreach ((string key, string name) in options)
            if (string.Equals(key, nameOrKey, StringComparison.Ordinal) ||
                string.Equals(name, nameOrKey, StringComparison.OrdinalIgnoreCase))
                return key;

        string valid = options.Count == 0
            ? "aucune"
            : string.Join(", ", options.Select(o => $"{o.Name} ({o.Key})"));
        throw new ArgumentException(
            $"Valeur « {nameOrKey} » inconnue pour « {propKey} ». Options : {valid}.",
            nameof(nameOrKey));
    }

    async Task<string> ResolvePropertyIdAsync(string propKey, CancellationToken ct)
    {
        _propertyIds ??= await LoadPropertyIdsAsync(ct).ConfigureAwait(false);

        if (_propertyIds.TryGetValue(propKey, out string? id))
            return id;

        throw new InvalidOperationException(
            $"Propriété « {propKey} » introuvable dans l'espace : ses options ne peuvent être résolues.");
    }

    async Task<Dictionary<string, string>> LoadPropertyIdsAsync(CancellationToken ct)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        await foreach (JsonObject root in PagedRead.PagesAsync(
            "property_ids", (offset, token) => _api.ListPropertiesAsync(offset, PageLimit, token), ct).ConfigureAwait(false))
        {
            foreach (JsonNode? node in root["data"]?.AsArray() ?? [])
            {
                if (node is not JsonObject p) continue;
                string? key = p["key"]?.GetValue<string>();
                string? id = p["id"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(id))
                    map[key] = id;
            }
        }
        return map;
    }

    async Task<IReadOnlyList<(string Key, string Name)>> ListOptionsAsync(
        string propertyId, CancellationToken ct)
    {
        var options = new List<(string, string)>();
        await foreach (JsonObject root in PagedRead.PagesAsync(
            "property_options", (offset, token) => _api.ListPropertyTagsAsync(propertyId, offset, PageLimit, token), ct)
            .ConfigureAwait(false))
        {
            foreach (JsonNode? node in root["data"]?.AsArray() ?? [])
            {
                if (node is not JsonObject t) continue;
                string? key = t["key"]?.GetValue<string>();
                if (string.IsNullOrEmpty(key)) continue;
                string name = t["name"]?.GetValue<string>() ?? key;
                options.Add((key, name));
            }
        }
        return options;
    }
}
