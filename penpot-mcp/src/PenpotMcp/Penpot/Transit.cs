using System.Text;
using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

/// <summary>
/// The body of update-file as transit+json (verbose), the format of Penpot's own web client.
/// Why: in a mod-obj set operation, val is typed any, so Penpot does not decode it. Sent as
/// JSON, a uuid there stays a string and the shape fails validation (component-id,
/// component-file, variant-id, seen on Penpot 2.19.3). In transit a uuid is "~u…" and
/// arrives typed. Every other string is decoded by the schema, as with JSON.
/// </summary>
public static class Transit
{
    /// <summary>Shape attributes whose value is a uuid.</summary>
    private static readonly HashSet<string> UuidAttrs =
        ["component-id", "component-file", "variant-id", "shape-ref", "parent-id", "frame-id"];

    /// <summary>Keys become keywords ("~:kebab-case"), as Penpot's JSON reader would make them.</summary>
    public static JsonNode? Encode(JsonNode? node) => node switch
    {
        JsonObject o => EncodeObject(o),
        JsonArray a => new JsonArray(a.Select(Encode).ToArray()),
        JsonValue v when v.TryGetValue<string>(out var s) => JsonValue.Create(Escape(s)),
        _ => node?.DeepClone(),
    };

    /// <summary>Keys whose value is a keyword of Penpot; in a set operation nothing decodes it, so it goes as one.</summary>
    private static readonly HashSet<string> KeywordValues = ["strokeStyle", "strokeAlignment"];

    private static JsonObject EncodeObject(JsonObject o)
    {
        var uuidVal = o["type"] is JsonValue t && t.TryGetValue<string>(out var type) && type == "set"
                      && o["attr"] is JsonValue a && a.TryGetValue<string>(out var attr) && UuidAttrs.Contains(attr);
        // touched is a set of keywords; in a set operation nothing decodes it, so it goes as a transit set.
        var touchedVal = o["type"] is JsonValue t2 && t2.TryGetValue<string>(out var type2) && type2 == "set"
                         && o["attr"] is JsonValue a2 && a2.TryGetValue<string>(out var attr2) && attr2 == "touched";
        // selrect and points are records of Penpot (Rect, Point); in a set operation they must arrive tagged.
        var geometryAttr = o["type"] is JsonValue t3 && t3.TryGetValue<string>(out var type3) && type3 == "set"
                           && o["attr"] is JsonValue a3 && a3.TryGetValue<string>(out var attr3) ? attr3 : null;
        var moving = o["type"] is JsonValue t4 && t4.TryGetValue<string>(out var type4) && type4 == "mov-objects";
        var result = new JsonObject();
        foreach (var (key, value) in o)
        {
            if (moving && key is "pageId" or "parentId" or "shapes")
            {
                result["~:" + Kebab(key)] = value is JsonArray ids
                    ? new JsonArray(ids.Select(n => (JsonNode)JsonValue.Create("~u" + n!.GetValue<string>())!).ToArray())
                    : JsonValue.Create("~u" + value!.GetValue<string>());
                continue;
            }
            var encoded = uuidVal && key == "val" && value is JsonValue v && v.TryGetValue<string>(out var s) && Guid.TryParse(s, out var g)
                ? JsonValue.Create("~u" + g.ToString("D"))
                : touchedVal && key == "val" && value is JsonArray groups
                    ? new JsonObject { ["~#set"] = new JsonArray(groups.Select(n => (JsonNode)JsonValue.Create("~:" + n!.GetValue<string>())!).ToArray()) }
                    : key == "val" && geometryAttr == "selrect" && value is JsonObject rect
                        ? new JsonObject { ["~#rect"] = Encode(rect) }
                        : key == "val" && geometryAttr == "points" && value is JsonArray points
                            ? new JsonArray(points.Select(p => (JsonNode)new JsonObject { ["~#point"] = Encode(p) }).ToArray())
                            : KeywordValues.Contains(key) && value is JsonValue kv && kv.TryGetValue<string>(out var keyword)
                                ? JsonValue.Create("~:" + keyword)
                                : Encode(value);
            result["~:" + Kebab(key)] = encoded;
        }
        return result;
    }

    /// <summary>A string that begins with a transit marker is escaped with a leading "~".</summary>
    private static string Escape(string s) =>
        s.Length > 0 && s[0] is '~' or '^' or '`' ? "~" + s : s;

    private static string Kebab(string key)
    {
        var sb = new StringBuilder(key.Length + 4);
        foreach (var c in key)
        {
            if (char.IsUpper(c)) sb.Append('-').Append(char.ToLowerInvariant(c));
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
