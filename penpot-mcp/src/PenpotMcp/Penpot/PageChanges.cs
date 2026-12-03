using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

/// <summary>Page-level changes. No builder for any deletion exists, on purpose.</summary>
public static class PageChanges
{
    public static JsonObject AddPage(Guid id, string name) =>
        new() { ["type"] = "add-page", ["id"] = id.ToString(), ["name"] = name };

    public static JsonObject RenamePage(Guid id, string name) =>
        new() { ["type"] = "mod-page", ["id"] = id.ToString(), ["name"] = name };

    public static JsonObject MovePage(Guid id, int index) =>
        new() { ["type"] = "mov-page", ["id"] = id.ToString(), ["index"] = index };

    /// <summary>attr is kebab-case because it is a value, not a key.</summary>
    public static JsonObject SetThumbnail(Guid boardId, Guid pageId, bool on) => new()
    {
        ["type"] = "mod-obj",
        ["id"] = boardId.ToString(),
        ["pageId"] = pageId.ToString(),
        ["operations"] = new JsonArray(new JsonObject
        {
            ["type"] = "set",
            ["attr"] = "use-for-thumbnail",
            ["val"] = on ? true : null,
        }),
    };
}
