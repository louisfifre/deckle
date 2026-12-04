using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

/// <summary>Changes that make a main component (Penpot 2.19.3: add-component, then the shapes become its main instance).</summary>
public static class ComponentChanges
{
    /// <summary>Penpot's split-group-name: pieces of the name on '/', trimmed, empty ones dropped; the last is the name.</summary>
    public static (string Name, string Path) Split(string full)
    {
        var parts = full.Split('/').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (parts.Count == 0) return ("", "");
        return (parts[^1], string.Join(" / ", parts.Take(parts.Count - 1)));
    }

    /// <summary>Penpot's merge-path-item: the path and the name joined with " / ".</summary>
    public static string FullName(string? path, string? name) =>
        string.IsNullOrEmpty(path) ? name ?? "" : $"{path} / {name}";

    /// <summary>The variant properties of a component of data.components, by name.</summary>
    public static Dictionary<string, string> VariantProperties(JsonObject c)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (c["variantProperties"] is JsonArray array)
            foreach (var p in array.OfType<JsonObject>())
                if (p["name"] is JsonValue n && n.TryGetValue<string>(out var name))
                    map[name.Trim()] = (p["value"] is JsonValue v && v.TryGetValue<string>(out var value) ? value : "").Trim();
        return map;
    }

    public static string DescribeVariant(JsonObject c) =>
        string.Join(", ", VariantProperties(c).Select(p => $"{p.Key}={p.Value}"));

    /// <summary>
    /// The note of a component, as Penpot's editor sets it: mod-component with annotation. mod-component
    /// drops the variant id and properties it is not given, so they are sent again.
    /// </summary>
    public static JsonObject Annotate(JsonObject component, string note)
    {
        var change = new JsonObject { ["type"] = "mod-component", ["id"] = component["id"]!.DeepClone(), ["annotation"] = note };
        if (component["variantId"] is { } variantId) change["variantId"] = variantId.DeepClone();
        if (component["variantProperties"] is { } props) change["variantProperties"] = props.DeepClone();
        return change;
    }

    public static bool IsDeleted(JsonObject c) => c["deleted"] is JsonValue d && d.TryGetValue<bool>(out var gone) && gone;

    public static JsonObject AddComponent(Guid id, string name, string path, Guid mainInstanceId, Guid mainInstancePage) => new()
    {
        ["type"] = "add-component",
        ["id"] = id.ToString(),
        ["name"] = name,
        ["path"] = path,
        ["mainInstanceId"] = mainInstanceId.ToString(),
        ["mainInstancePage"] = mainInstancePage.ToString(),
    };

    /// <summary>A variant: the component carries the container id and its properties, in the shared order.</summary>
    public static JsonObject AddVariantComponent(Guid id, string name, string path, Guid mainInstanceId, Guid mainInstancePage,
        Guid containerId, IReadOnlyList<KeyValuePair<string, string>> properties)
    {
        var change = AddComponent(id, name, path, mainInstanceId, mainInstancePage);
        change["variantId"] = containerId.ToString();
        var props = new JsonArray();
        foreach (var (n, v) in properties) props.Add(new JsonObject { ["name"] = n, ["value"] = v });
        change["variantProperties"] = props;
        return change;
    }

    public static JsonObject MarkVariantContainer(Guid boardId, Guid pageId) =>
        ModObj(boardId, pageId, ("is-variant-container", JsonValue.Create(true)));

    /// <summary>The child board becomes a variant main: root of the component, named as the set, with its variant id and name.</summary>
    public static JsonObject MarkVariantRoot(Guid boardId, Guid pageId, Guid componentId, Guid fileId,
        string fullName, Guid containerId, IReadOnlyList<KeyValuePair<string, string>> properties) =>
        ModObj(boardId, pageId,
            ("component-id", JsonValue.Create(componentId.ToString())),
            ("component-file", JsonValue.Create(fileId.ToString())),
            ("component-root", JsonValue.Create(true)),
            ("main-instance", JsonValue.Create(true)),
            ("shape-ref", null),
            ("touched", null),
            ("name", JsonValue.Create(fullName)),
            ("variant-id", JsonValue.Create(containerId.ToString())),
            ("variant-name", JsonValue.Create(string.Join(", ", properties.Select(p => p.Value).Where(v => v.Length > 0)))));

    public static JsonObject Rename(Guid shapeId, Guid pageId, string name) =>
        ModObj(shapeId, pageId, ("name", JsonValue.Create(name)));

    /// <summary>The board becomes the main instance: it is the component root.</summary>
    public static JsonObject MarkMainRoot(Guid boardId, Guid pageId, Guid componentId, Guid fileId) =>
        ModObj(boardId, pageId,
            ("component-id", JsonValue.Create(componentId.ToString())),
            ("component-file", JsonValue.Create(fileId.ToString())),
            ("component-root", JsonValue.Create(true)),
            ("main-instance", JsonValue.Create(true)),
            ("shape-ref", null),
            ("touched", null));

    /// <summary>A descendant of the main instance: not a root; its own current values of the other five attributes are carried.</summary>
    public static JsonObject MarkMainChild(Guid shapeId, Guid pageId, JsonObject shape) =>
        ModObj(shapeId, pageId,
            ("component-id", shape["componentId"]?.DeepClone()),
            ("component-file", shape["componentFile"]?.DeepClone()),
            ("component-root", null),
            ("main-instance", shape["mainInstance"]?.DeepClone()),
            ("shape-ref", shape["shapeRef"]?.DeepClone()),
            ("touched", shape["touched"]?.DeepClone()));

    public static JsonObject MovObjects(Guid pageId, Guid parentId, Guid shapeId, int index) => new()
    {
        ["type"] = "mov-objects", ["pageId"] = pageId.ToString(), ["parentId"] = parentId.ToString(),
        ["shapes"] = new JsonArray(shapeId.ToString()), ["index"] = index,
    };

    public static JsonObject ModObj(Guid id, Guid pageId, params (string Attr, JsonNode? Val)[] sets)
    {
        var operations = new JsonArray();
        foreach (var (attr, val) in sets)
            operations.Add(new JsonObject { ["type"] = "set", ["attr"] = attr, ["val"] = val });
        return new JsonObject
        {
            ["type"] = "mod-obj", ["id"] = id.ToString(), ["pageId"] = pageId.ToString(), ["operations"] = operations,
        };
    }
}
