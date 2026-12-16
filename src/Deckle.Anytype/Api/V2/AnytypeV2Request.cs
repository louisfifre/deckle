using System.Net.Http;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

internal sealed record AnytypeV2Request(
    HttpMethod Method,
    string Path,
    JsonNode? Body = null,
    IReadOnlyList<KeyValuePair<string, string>>? Query = null,
    string? IfMatch = null,
    string? IdempotencyKey = null,
    bool ReadOnly = false,
    string? SpaceId = null)
{
    public bool IsReplaySafe => Method == HttpMethod.Get || ReadOnly || IdempotencyKey is not null;
}
