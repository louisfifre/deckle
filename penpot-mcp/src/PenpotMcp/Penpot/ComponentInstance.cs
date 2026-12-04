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

    /// <summary>
    /// Replaces, in the copies just made, the label (the first text that is not a lone icon glyph), the icon (the first
    /// text that is one glyph of the private use area) and the texts named in slots. The copies are marked touched, so a
    /// later sync of the library keeps them. Returns what was changed, in words; throws when the component has no such text.
    /// </summary>
    public static string Override(IReadOnlyList<JsonObject> added, string name, string? label, string? glyph,
        IReadOnlyDictionary<string, string>? slots = null)
    {
        var everything = added.Select(c => (JsonObject)c["obj"]!).ToList();
        var keyed = Keyed(everything).Where(k => k.Shape["type"]?.GetValue<string>() == "text").ToList();
        var texts = keyed.Select(k => k.Shape).ToList();
        var said = new List<string>();
        foreach (var (slot, value) in slots ?? new Dictionary<string, string>())
        {
            var shape = (keyed.FirstOrDefault(k => PlainText.Same(k.Key, slot)).Shape
                         ?? (slot.Contains('/') ? null : texts.FirstOrDefault(o => PlainText.Same(o["name"]?.GetValue<string>(), slot))))
                ?? throw new InvalidOperationException(
                    $"{name}: the component has no text named « {slot} ». Its texts: {string.Join(", ", TextSlots(everything).Select(t => $"« {t} »"))}.");
            SetText(shape, value);
            said.Add($"{slot} « {value} »");
        }
        if (label is not null)
        {
            var labelShape = texts.FirstOrDefault(o => !IsGlyphText(o))
                ?? throw new InvalidOperationException($"{name}: the component has no label to change: omit text.");
            if (label.Length == 0)
            {
                labelShape["hidden"] = true;
                Touch(labelShape, "visibility-group");
                said.Add("label hidden");
            }
            else
            {
                if (labelShape["hidden"] is not null) { labelShape.Remove("hidden"); Touch(labelShape, "visibility-group"); }
                SetText(labelShape, label);
                said.Add($"label « {label} »");
            }
        }
        if (glyph is not null)
        {
            var icon = texts.FirstOrDefault(IsGlyphText)
                ?? throw new InvalidOperationException($"{name}: the component has no icon to change: omit glyph.");
            if (glyph.Length == 0)
            {
                icon["hidden"] = true;
                Touch(icon, "visibility-group");
                said.Add("icon hidden");
            }
            else
            {
                if (icon["hidden"] is not null) { icon.Remove("hidden"); Touch(icon, "visibility-group"); }
                SetText(icon, glyph);
                said.Add($"icon U+{char.ConvertToUtf32(glyph, 0):X4}");
            }
        }
        return string.Join(", ", said);
    }

    public static void Touch(JsonObject shape, string group)
    {
        var touched = shape["touched"] as JsonArray ?? new JsonArray();
        if (!touched.Any(t => t?.GetValue<string>() == group)) touched.Add(group);
        shape["touched"] = touched;
    }

    /// <summary>The names of the texts of a component that are not a lone icon glyph, as texts can name them: Inner/Text for a text of a nested instance.</summary>
    public static IEnumerable<string> TextSlots(IReadOnlyList<JsonObject> shapes) =>
        Keyed(shapes).Where(k => k.Shape["type"]?.GetValue<string>() == "text" && !IsGlyphText(k.Shape)).Select(k => k.Key);

    /// <summary>Each text of a group of shapes (the first is the root) with its slot name: its own name, or Inner/Text when the nearest instance above it, below the root, is a nested one.</summary>
    public static IReadOnlyList<(JsonObject Shape, string Key)> Keyed(IReadOnlyList<JsonObject> shapes)
    {
        var byId = new Dictionary<string, JsonObject>();
        foreach (var s in shapes) if (s["id"]?.GetValue<string>() is { } id) byId[id] = s;
        JsonObject? Parent(JsonObject s) => s["parentId"]?.GetValue<string>() is { } p && byId.TryGetValue(p, out var found) && found != s ? found : null;
        static bool IsInstance(JsonObject s) =>
            s["componentId"] is not null && !(s["mainInstance"] is JsonValue m && m.TryGetValue<bool>(out var main) && main);
        return shapes.Select(s =>
        {
            var name = s["name"]?.GetValue<string>() ?? "";
            for (var up = Parent(s); up is not null && Parent(up) is not null; up = Parent(up))
                if (IsInstance(up)) return (s, (up["name"]?.GetValue<string>() ?? "") + "/" + name);
            return (s, name);
        }).ToList();
    }

    public static IEnumerable<string> Icons(IEnumerable<JsonObject> shapes) =>
        shapes.Where(o => o["type"]?.GetValue<string>() == "text" && IsGlyphText(o))
            .Select(o => char.ConvertToUtf32(Leaves(o).Select(l => l["text"]?.GetValue<string>() ?? "").Aggregate("", string.Concat), 0).ToString("X4"));

    /// <summary>The texts whose content was changed on the instance (touched for content).</summary>
    public static IEnumerable<JsonObject> ChangedTexts(IEnumerable<JsonObject> shapes) =>
        shapes.Where(o => o["type"]?.GetValue<string>() == "text" && o["hidden"] is not JsonValue
                          && (o["touched"] as JsonArray ?? []).Any(t => t?.GetValue<string>() == "content-group"));

    public static bool AutoWidth(JsonObject o) =>
        o["type"]?.GetValue<string>() == "text" && o["growType"]?.GetValue<string>() == "auto-width";

    public static bool IsLabel(JsonObject o) => o["type"]?.GetValue<string>() == "text" && !IsGlyphText(o);

    public static bool IsGlyphText(JsonObject o) =>
        Leaves(o).Select(l => l["text"]?.GetValue<string>() ?? "").Aggregate("", string.Concat) is var t
        && t.EnumerateRunes().Count() == 1 && t.EnumerateRunes().First().Value is >= 0xE000 and <= 0xF8FF;

    public static IEnumerable<JsonObject> Leaves(JsonObject text)
    {
        var stack = new Stack<JsonNode?>();
        stack.Push(text["content"]);
        var found = new List<JsonObject>();
        void Walk(JsonNode? node)
        {
            if (node is not JsonObject o) return;
            if (o.ContainsKey("text") && o["children"] is null) { found.Add(o); return; }
            if (o["children"] is JsonArray kids) foreach (var k in kids) Walk(k);
        }
        Walk(text["content"]);
        return found;
    }

    /// <summary>Keeps the first paragraph and its first run, with the new text; the editor recomputes the layout.</summary>
    public static void SetText(JsonObject text, string value)
    {
        var first = Leaves(text).FirstOrDefault() ?? throw new InvalidOperationException("the text has no run to change");
        first["text"] = value;
        if (text["content"] is JsonObject root && root["children"] is JsonArray sets && sets.FirstOrDefault() is JsonObject set
            && set["children"] is JsonArray paragraphs && paragraphs.FirstOrDefault() is JsonObject paragraph)
        {
            set["children"] = new JsonArray(paragraph.DeepClone());
            root["children"] = new JsonArray(set.DeepClone());
            var kept = (JsonObject)((JsonObject)root["children"]![0]!)["children"]![0]!;
            kept["children"] = new JsonArray(first.DeepClone());
        }
        text.Remove("positionData");
        Touch(text, "content-group");
    }

    /// <summary>The color of every run of a text.</summary>
    public static void SetTextFills(JsonObject text, JsonArray fills)
    {
        foreach (var leaf in Leaves(text)) leaf["fills"] = fills.DeepClone();
        text.Remove("positionData");
    }

    public sealed record Resized(double Width, double Height, IReadOnlyDictionary<Guid, Rect> Rects, string? Floor = null);

    /// <summary>
    /// The boxes of an instance (root first) once it is width by height, null keeping the axis. A shape that spans the
    /// whole axis stretches with it, so does the label across; one whose center is within 1 px of the center on an axis stays centered on that axis; any other keeps its distance to the nearest edge. The size
    /// never goes below what keeps every shape inside the instance and above 1. Only the boxes that change are returned.
    /// </summary>
    public static Resized Resize(IReadOnlyList<(Guid Id, JsonObject Shape)> shapes, double? width, double? height)
    {
        static double D(JsonNode? n) => n?.GetValue<double>() ?? 0;
        static Rect R(JsonObject o) => new(D(o["x"]), D(o["y"]), D(o["width"]), D(o["height"]));
        var root = R(shapes[0].Shape);
        var kids = shapes.Skip(1).Select(k => (k.Id, Box: R(k.Shape), Label: IsLabel(k.Shape))).ToList();
        var label = kids.FirstOrDefault(k => k.Label).Id;

        static (double Total, List<(double Start, double Length)> Parts, int Limit) Axis(
            IReadOnlyList<(double Start, double Length, bool Label)> parts, double total, double? asked)
        {
            var info = parts.Select(p =>
            {
                var far = total - p.Start - p.Length;
                var stretches = p.Label || (p.Start <= 1 && far <= 1);
                return (p.Start, p.Length, Far: far, Stretches: stretches, Centered: !stretches && Math.Abs(p.Start - far) <= 2);
            }).ToList();
            var floors = info.Select(p => p.Stretches ? 1 - p.Length : p.Centered ? -2 * Math.Min(p.Start, p.Far) : -Math.Max(p.Start, p.Far)).ToList();
            var floor = floors.Append(1 - total).Max();
            var delta = Math.Max((asked ?? total) - total, floor);
            var limit = (asked ?? total) - total < floor && floors.Count > 0 && floors.Max() >= 1 - total ? floors.IndexOf(floors.Max()) : -1;
            return (total + delta, info.Select(p => p.Stretches ? (p.Start, p.Length + delta)
                : p.Centered ? (p.Start + delta / 2, p.Length)
                : p.Start <= p.Far ? (p.Start, p.Length) : (p.Start + delta, p.Length)).ToList(), limit);
        }

        var across = Axis(kids.Select(k => (k.Box.X - root.X, k.Box.Width, k.Id == label && label != Guid.Empty)).ToList(), root.Width, width);
        var down = Axis(kids.Select(k => (k.Box.Y - root.Y, k.Box.Height, false)).ToList(), root.Height, height);
        var rects = new Dictionary<Guid, Rect>();
        var now = new Rect(root.X, root.Y, across.Total, down.Total);
        if (Differs(now, root)) rects[shapes[0].Id] = now;
        for (var i = 0; i < kids.Count; i++)
        {
            var box = new Rect(root.X + across.Parts[i].Start, root.Y + down.Parts[i].Start, across.Parts[i].Length, down.Parts[i].Length);
            if (Differs(box, kids[i].Box)) rects[kids[i].Id] = box;
        }
        string Named(int i) => $"« {shapes[i + 1].Shape["name"]?.GetValue<string>()} »";
        var floor = string.Join(", ", new[] { across.Limit < 0 ? null : $"{Named(across.Limit)} sets the width", down.Limit < 0 ? null : $"{Named(down.Limit)} sets the height" }.OfType<string>());
        return new Resized(across.Total, down.Total, rects, floor.Length == 0 ? null : floor);
    }

    private static bool Differs(Rect a, Rect b) =>
        Math.Abs(a.X - b.X) > 1e-6 || Math.Abs(a.Y - b.Y) > 1e-6 || Math.Abs(a.Width - b.Width) > 1e-6 || Math.Abs(a.Height - b.Height) > 1e-6;

    /// <summary>Writes the boxes of a Resize into the shapes about to be added; each is marked touched for geometry, so a library sync keeps it.</summary>
    public static void Apply(IEnumerable<(Guid Id, JsonObject Shape)> shapes, Resized resized)
    {
        foreach (var (id, shape) in shapes)
        {
            if (!resized.Rects.TryGetValue(id, out var rect)) continue;
            foreach (var (attr, val) in Shapes.Placed(rect)) shape[attr] = val;
            if (shape["type"]?.GetValue<string>() == "text") shape.Remove("positionData");
            if (AutoWidth(shape)) shape["growType"] = "fixed";
            var touched = shape["touched"] as JsonArray ?? new JsonArray();
            if (!touched.Any(t => t?.GetValue<string>() == "geometry-group")) touched.Add("geometry-group");
            shape["touched"] = touched;
        }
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
