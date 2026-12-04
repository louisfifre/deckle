using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

public static class ComponentInstance
{
    // not measured against the live API
    public static IReadOnlyList<JsonObject> Instantiate(
        Guid pageId, Guid parentId, Guid frameId, double x, double y,
        Guid libraryFileId, Guid componentId,
        IReadOnlyDictionary<Guid, JsonObject> mainObjects, Guid mainInstanceId)
    {
        var main = mainObjects[mainInstanceId];
        var originals = new List<Guid>();
        Collect(mainInstanceId);
        var idMap = originals.ToDictionary(o => o, _ => Guid.NewGuid());

        double dx = x - main["x"]!.GetValue<double>();
        double dy = y - main["y"]!.GetValue<double>();

        var changes = new List<JsonObject>();
        foreach (var original in originals)
        {
            var obj = (JsonObject)mainObjects[original].DeepClone();
            var isRoot = original == mainInstanceId;
            obj["id"] = idMap[original].ToString();
            if (isRoot)
            {
                obj["parentId"] = parentId.ToString();
                obj["frameId"] = frameId.ToString();
            }
            else
            {
                obj["parentId"] = Remap(obj["parentId"], parentId);
                obj["frameId"] = Remap(obj["frameId"], frameId);
            }
            if (obj["shapes"] is JsonArray kids)
            {
                var mapped = new JsonArray();
                foreach (var k in kids) mapped.Add(Remap(k, Guid.Empty));
                obj["shapes"] = mapped;
            }
            Translate(obj, dx, dy);
            obj["shapeRef"] = original.ToString();
            obj.Remove("mainInstance");
            obj.Remove("touched");
            obj.Remove("variantId");
            obj.Remove("variantName");
            if (isRoot)
            {
                obj["componentId"] = componentId.ToString();
                obj["componentFile"] = libraryFileId.ToString();
                obj["componentRoot"] = true;
            }
            changes.Add(new JsonObject
            {
                ["type"] = "add-obj",
                ["id"] = obj["id"]!.GetValue<string>(),
                ["pageId"] = pageId.ToString(),
                ["frameId"] = obj["frameId"]!.GetValue<string>(),
                ["parentId"] = obj["parentId"]!.GetValue<string>(),
                ["ignoreTouched"] = true,
                ["obj"] = obj,
            });
        }
        return changes;

        void Collect(Guid id)
        {
            if (originals.Contains(id) || !mainObjects.TryGetValue(id, out var shape)) return;
            originals.Add(id);
            if (shape["shapes"] is JsonArray kids)
                foreach (var k in kids)
                    if (Guid.TryParse(k?.GetValue<string>(), out var child)) Collect(child);
        }

        JsonNode Remap(JsonNode? node, Guid fallback) =>
            JsonValue.Create(Guid.TryParse(node?.GetValue<string>(), out var old) && idMap.TryGetValue(old, out var mapped)
                ? mapped.ToString()
                : fallback.ToString())!;
    }

    private static void Translate(JsonObject obj, double dx, double dy)
    {
        Shift(obj, "x", dx);
        Shift(obj, "y", dy);
        if (obj["selrect"] is JsonObject sel)
        {
            Shift(sel, "x", dx); Shift(sel, "x1", dx); Shift(sel, "x2", dx);
            Shift(sel, "y", dy); Shift(sel, "y1", dy); Shift(sel, "y2", dy);
        }
        if (obj["points"] is JsonArray points)
            foreach (var p in points.OfType<JsonObject>()) { Shift(p, "x", dx); Shift(p, "y", dy); }
    }

    private static void Shift(JsonObject o, string key, double delta)
    {
        if (o[key] is JsonValue v && v.TryGetValue<double>(out var d)) o[key] = d + delta;
    }
}
