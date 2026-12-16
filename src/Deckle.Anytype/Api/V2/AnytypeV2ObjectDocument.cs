using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record AnytypeV2ObjectDocument(JsonObject Body, string? ETag)
{
    public string? Id => Body["id"]?.GetValue<string>();

    public JsonObject? Properties => Body["properties"] as JsonObject;

    public JsonArray? Blocks => Body["blocks"] as JsonArray;

    public JsonArray? Outline => Body["outline"] as JsonArray;
}
