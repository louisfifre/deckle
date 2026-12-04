using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

public static class PageCopy
{
    /// <summary>
    /// One add-obj per object but the root frame, parents before children, ids kept. With only, just
    /// those shapes of the page itself and what they hold.
    /// </summary>
    public static IReadOnlyList<JsonObject> CopyInto(Guid targetPageId, IReadOnlyDictionary<Guid, JsonObject> sourceObjects,
        IReadOnlySet<Guid>? only = null)
    {
        var changes = new List<JsonObject>();
        if (!sourceObjects.TryGetValue(Shapes.Root, out var root)) return changes;
        var seen = new HashSet<Guid> { Shapes.Root };
        Walk(root);
        return changes;

        void Walk(JsonObject parent)
        {
            if (parent["shapes"] is not JsonArray children) return;
            foreach (var childNode in children)
            {
                if (!Guid.TryParse(childNode?.GetValue<string>(), out var id)) continue;
                if (parent == root && only is not null && !only.Contains(id)) continue;
                if (!seen.Add(id) || !sourceObjects.TryGetValue(id, out var source)) continue;
                var obj = (JsonObject)source.DeepClone();
                obj.Remove("useForThumbnail");
                changes.Add(new JsonObject
                {
                    ["type"] = "add-obj",
                    ["id"] = id.ToString(),
                    ["pageId"] = targetPageId.ToString(),
                    ["frameId"] = obj["frameId"]?.GetValue<string>() ?? Shapes.Root.ToString(),
                    ["parentId"] = obj["parentId"]?.GetValue<string>() ?? Shapes.Root.ToString(),
                    ["obj"] = obj,
                });
                Walk(source);
            }
        }
    }
}
