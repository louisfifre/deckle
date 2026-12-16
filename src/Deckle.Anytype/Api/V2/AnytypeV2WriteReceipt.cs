using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record AnytypeV2TemplateReceipt(string? Id, string? Name, string? Source)
{
    public const string RequestSource = "request";
    public const string TypeDefaultSource = "type_default";

    public bool IsTypeDefault => Source == TypeDefaultSource;
}

public sealed record AnytypeV2WriteReceipt(
    int Status,
    JsonObject? Body,
    string? ETag,
    bool Replayed,
    int? RateLimitRemaining)
{
    public bool WasDryRun => Body?["dry_run"] is JsonValue value
        && value.TryGetValue(out bool dryRun) && dryRun;

    public JsonObject? CreatedBlocks => Body?["created_blocks"] as JsonObject;

    public JsonObject? DiffStats => Body?["diff_stats"] as JsonObject;

    public AnytypeV2TemplateReceipt? Template =>
        Body?["template"] is JsonObject template
            ? new AnytypeV2TemplateReceipt(
                StringOf(template, "id"),
                StringOf(template, "name"),
                StringOf(template, "source"))
            : null;

    private static string? StringOf(JsonObject node, string name) =>
        node[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
}
