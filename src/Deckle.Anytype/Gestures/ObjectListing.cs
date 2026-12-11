using System.Text.Json.Nodes;

namespace Deckle.Anytype;

internal static class ObjectListing
{
    public static async Task<IReadOnlyList<JsonObject>> AllOfTypesAsync(
        AnytypeApiClient api, string spaceId, IReadOnlyList<string> typeKeys, CancellationToken ct)
    {
        var objects = new List<JsonObject>();
        await foreach (JsonObject root in PagedRead.PagesAsync(
            "object_listing", (offset, token) => api.SearchAsync(
                spaceId, string.Empty, typeKeys, offset, AnytypeApiClient.SearchPageMax, token), ct)
            .ConfigureAwait(false))
        {
            foreach (JsonNode? node in root["data"]?.AsArray() ?? [])
                if (node is JsonObject obj) objects.Add(obj);
        }
        return objects;
    }
}
