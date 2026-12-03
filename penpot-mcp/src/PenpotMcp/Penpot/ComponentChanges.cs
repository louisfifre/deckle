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

    public static JsonObject AddComponent(Guid id, string name, string path, Guid mainInstanceId, Guid mainInstancePage) => new()
    {
        ["type"] = "add-component",
        ["id"] = id.ToString(),
        ["name"] = name,
        ["path"] = path,
        ["mainInstanceId"] = mainInstanceId.ToString(),
        ["mainInstancePage"] = mainInstancePage.ToString(),
    };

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

    private static JsonObject ModObj(Guid id, Guid pageId, params (string Attr, JsonNode? Val)[] sets)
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
