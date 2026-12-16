using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record AnytypeV2Response(
    int Status,
    JsonNode? Body,
    string? ETag,
    bool Replayed,
    int? RateLimitRemaining);
