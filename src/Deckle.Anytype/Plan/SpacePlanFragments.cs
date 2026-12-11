using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public static class SpacePlanFragments
{
    private static readonly string[] TypeFields =
        ["key", "name", "plural_name", "layout", "description", "icon", "properties", "panel", "views"];

    public static JsonObject ForType(JsonArray spaceProperties, JsonObject typeArgs)
    {
        foreach (KeyValuePair<string, JsonNode?> field in typeArgs)
            if (!TypeFields.Contains(field.Key, StringComparer.Ordinal))
                throw new ArgumentException(
                    $"Unknown field '{field.Key}' for a type. Fields: {string.Join(", ", TypeFields)}.");
        Required(typeArgs, "key");
        Required(typeArgs, "name");

        var byKey = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (JsonObject property in spaceProperties.OfType<JsonObject>())
            if (property["key"]?.GetValue<string>() is { Length: > 0 } k) byKey[k] = property;

        var own = new List<string>();
        void Add(JsonNode? node, string where)
        {
            foreach (JsonNode? item in node as JsonArray ?? [])
            {
                string name = item is JsonValue v && v.TryGetValue(out string? s) && !string.IsNullOrEmpty(s)
                    ? s
                    : throw new ArgumentException($"{where} must hold property keys as strings.");
                if (!own.Contains(name, StringComparer.Ordinal)) own.Add(name);
            }
        }
        Add(typeArgs["properties"], "properties");
        JsonObject? panel = typeArgs["panel"] as JsonObject;
        if (typeArgs["panel"] is not null && panel is null) throw new ArgumentException("panel must be an object {featured, hidden}.");
        Add(panel?["featured"], "panel.featured");
        Add(panel?["hidden"], "panel.hidden");

        var declared = new JsonArray();
        foreach (string property in own)
            if (byKey.TryGetValue(property, out JsonObject? live))
                declared.Add(live.DeepClone());
            else if (!KnownProperties.IsKnown(property) || IsRenamed(property))
                throw new ArgumentException(
                    $"Property '{property}' is not in the space. Create it first (schema_apply or space_plan_apply), or pick one of: "
                    + string.Join(", ", byKey.Keys.Order(StringComparer.Ordinal)) + ".");

        var type = new JsonObject();
        foreach (string field in TypeFields)
        {
            if (field is "properties" or "panel" || typeArgs[field] is null) continue;
            type[field] = typeArgs[field]!.DeepClone();
        }
        type["properties"] = new JsonArray(own.Select(p => (JsonNode?)JsonValue.Create(p)).ToArray());
        if (panel is not null)
            type["panel"] = new JsonObject
            {
                ["featured"] = panel["featured"]?.DeepClone() ?? new JsonArray(),
                ["hidden"] = panel["hidden"]?.DeepClone() ?? new JsonArray(),
            };

        return new JsonObject
        {
            ["plan_version"] = SpacePlan.CurrentVersion,
            ["properties"] = declared,
            ["types"] = new JsonArray { type },
        };
    }

    private static bool IsRenamed(string key) => key is "status" or "done" or "due_date";

    private static string Required(JsonObject args, string name) =>
        args[name] is JsonValue v && v.TryGetValue(out string? s) && !string.IsNullOrWhiteSpace(s)
            ? s
            : throw new ArgumentException($"Missing required type field '{name}'.");
}
