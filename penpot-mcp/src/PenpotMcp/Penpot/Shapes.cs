using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

public sealed record Rect(double X, double Y, double Width, double Height);

/// <summary>A team font as Penpot stores it: the id of the uploaded font, its family and the weight of the variant.</summary>
public sealed record TeamFont(Guid FontId, string Family, int Weight);

/// <summary>A run of a text with its own color, font weight and size.</summary>
public sealed record TextRun(string Text, string Color, double ColorOpacity, TeamFont? Font, int FontSize);

/// <summary>Colors, corner radii, border and layer opacity of a board, a rectangle or an ellipse.</summary>
public sealed record Look(
    string? FillColor, double FillOpacity, IReadOnlyList<double>? Radius = null,
    string? StrokeColor = null, double StrokeOpacity = 1, double StrokeWidth = 1, double? Opacity = null,
    Gradient? FillGradient = null, Gradient? StrokeGradient = null, IReadOnlyList<Shadow>? Shadows = null,
    double? BackgroundBlur = null, string StrokeAlignment = "inner");

/// <summary>A linear gradient; points are fractions of the shape's box, colors are already split into #RRGGBB and opacity.</summary>
public sealed record Gradient(
    double FromX, double FromY, double ToX, double ToY, IReadOnlyList<(double Offset, string Color, double Opacity)> Stops);

/// <summary>A drop shadow with its color split into #RRGGBB and opacity.</summary>
public sealed record Shadow(double X, double Y, double Blur, double Spread, string Color, double Opacity);

public static class Shapes
{
    public static readonly Guid Root = Guid.Empty;

    /// <summary>Turns #RRGGBB or #AARRGGBB (alpha first, as XAML writes it) into Penpot's 6-digit color and an opacity.</summary>
    public static (string Color, double Opacity) ParseColor(string hex)
    {
        if (hex.Length == 9)
            return ("#" + hex[3..], Math.Round(Convert.ToInt32(hex[1..3], 16) / 255.0, 3));
        return (hex, 1);
    }

    public static JsonObject Board(Guid id, Guid pageId, Guid parentId, string name, Rect r, string fill) =>
        Board(id, pageId, parentId, name, r, new Look(fill, 1));

    public static JsonObject Board(Guid id, Guid pageId, Guid parentId, string name, Rect r, Look look)
    {
        var obj = Base(id, "frame", pageId, parentId, name, r);
        obj["shapes"] = new JsonArray();
        obj["fills"] = Fills(look);
        Tail(obj, look);
        obj["hideFillOnExport"] = false;
        return Change(id, pageId, parentId, obj);
    }

    public static JsonObject Rectangle(Guid id, Guid pageId, Guid parentId, string name, Rect r, string fill) =>
        Rectangle(id, pageId, parentId, name, r, new Look(fill, 1));

    public static JsonObject Rectangle(Guid id, Guid pageId, Guid parentId, string name, Rect r, Look look)
    {
        var obj = Base(id, "rect", pageId, parentId, name, r);
        obj["fills"] = Fills(look);
        Tail(obj, look);
        return Change(id, pageId, parentId, obj);
    }

    /// <summary>An image is a rectangle with an image fill, as Penpot's web client makes one when an image is dropped.</summary>
    public static JsonObject Image(Guid id, Guid pageId, Guid parentId, string name, Rect r,
        Guid mediaId, double imageWidth, double imageHeight, string mediaType, IReadOnlyList<double>? radius, double? opacity)
    {
        var obj = Base(id, "rect", pageId, parentId, name, r);
        obj["fills"] = new JsonArray(new JsonObject
        {
            ["fillOpacity"] = 1,
            ["fillImage"] = new JsonObject
            {
                ["id"] = mediaId.ToString(), ["width"] = imageWidth, ["height"] = imageHeight,
                ["mtype"] = mediaType, ["keepAspectRatio"] = true,
            },
        });
        Tail(obj, new Look(null, 1, radius, Opacity: opacity));
        return Change(id, pageId, parentId, obj);
    }

    /// <summary>An ellipse is a "circle" in Penpot; it has no corner radii.</summary>
    public static JsonObject Ellipse(Guid id, Guid pageId, Guid parentId, string name, Rect r, Look look)
    {
        var obj = Base(id, "circle", pageId, parentId, name, r);
        obj["fills"] = Fills(look);
        obj["strokes"] = Strokes(look);
        if (look.Opacity is { } o) obj["opacity"] = o;
        AddShadows(obj, look);
        AddBackgroundBlur(obj, look);
        return Change(id, pageId, parentId, obj);
    }

    public static JsonObject Path(Guid id, Guid pageId, Guid parentId, string name, Rect bounds, IReadOnlyList<JsonObject> content,
        Look look, bool filled, string? cap)
    {
        var obj = Base(id, "path", pageId, parentId, name, bounds);
        obj["content"] = new JsonArray(content.Select(c => (JsonNode)c.DeepClone()).ToArray());
        obj["fills"] = filled ? Fills(look) : new JsonArray();
        var strokes = Strokes(look);
        if (cap is not null)
            foreach (var stroke in strokes.OfType<JsonObject>()) { stroke["strokeCapStart"] = cap; stroke["strokeCapEnd"] = cap; }
        obj["strokes"] = strokes;
        if (look.Opacity is { } o) obj["opacity"] = o;
        return Change(id, pageId, parentId, obj);
    }

    public static JsonObject Text(
        Guid id, Guid pageId, Guid parentId, string name, Rect r, string text, int fontSize,
        string color = "#000000", double colorOpacity = 1, TeamFont? font = null, double? opacity = null, bool centred = false,
        string? textAlign = null, string? verticalAlign = null, IReadOnlyList<TextRun>? runs = null)
    {
        var obj = Base(id, "text", pageId, parentId, name, r);
        obj["growType"] = "fixed";
        if (opacity is { } o) obj["opacity"] = o;
        if (centred) (textAlign, verticalAlign) = ("center", "center");
        obj["content"] = TextContent(runs ?? [new TextRun(text, color, colorOpacity, font, fontSize)], textAlign, verticalAlign);
        return Change(id, pageId, parentId, obj);
    }

    /// <summary>The content tree of a text (root, paragraph-set, paragraph, one leaf per run); what draw and change both write.</summary>
    public static JsonObject TextContent(IReadOnlyList<TextRun> runs, string? textAlign, string? verticalAlign)
    {
        static JsonObject Leaf(TextRun run)
        {
            var leaf = new JsonObject { ["text"] = run.Text };
            StyleLeaf(leaf, run.Font, run.FontSize);
            leaf["fills"] = Fills(run.Color, run.ColorOpacity);
            return leaf;
        }
        var paragraph = new JsonObject { ["type"] = "paragraph" };
        if (textAlign is not null) paragraph["textAlign"] = textAlign;
        paragraph["children"] = new JsonArray(runs.Select(run => (JsonNode)Leaf(run)).ToArray());
        var root = new JsonObject { ["type"] = "root" };
        if (verticalAlign is not null) root["verticalAlign"] = verticalAlign;
        root["children"] = new JsonArray(new JsonObject
        {
            ["type"] = "paragraph-set",
            ["children"] = new JsonArray(paragraph),
        });
        return root;
    }

    /// <summary>The font attributes of a text leaf; without a team font, Penpot's default family.</summary>
    public static void StyleLeaf(JsonObject leaf, TeamFont? font, int fontSize)
    {
        var size = fontSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (font is null)
        {
            leaf["fontFamily"] = "sourcesanspro";
            leaf["fontSize"] = size;
            leaf["fontWeight"] = "400";
            return;
        }
        var weight = font.Weight.ToString(System.Globalization.CultureInfo.InvariantCulture);
        leaf["fontId"] = "custom-" + font.FontId;
        leaf["fontFamily"] = font.Family;
        leaf["fontSize"] = size;
        leaf["fontVariantId"] = "normal-" + weight;
        leaf["fontWeight"] = weight;
        leaf["fontStyle"] = "normal";
    }

    private static Guid FrameOf(Guid parentId) => parentId == Root ? Root : parentId;

    private static JsonObject Base(Guid id, string type, Guid pageId, Guid parentId, string name, Rect r)
    {
        var obj = new JsonObject
        {
            ["id"] = id.ToString(),
            ["type"] = type,
            ["name"] = name,
            ["x"] = r.X,
            ["y"] = r.Y,
            ["width"] = r.Width,
            ["height"] = r.Height,
            ["rotation"] = 0,
        };
        AddGeometry(obj, r);
        obj["parentId"] = parentId.ToString();
        obj["frameId"] = FrameOf(parentId).ToString();
        return obj;
    }

    /// <summary>The one geometry helper: selrect, points (TL, TR, BR, BL), identity transform and inverse.</summary>
    private static void AddGeometry(JsonObject obj, Rect r)
    {
        double x2 = r.X + r.Width, y2 = r.Y + r.Height;
        obj["selrect"] = new JsonObject
        {
            ["x"] = r.X, ["y"] = r.Y, ["width"] = r.Width, ["height"] = r.Height,
            ["x1"] = r.X, ["y1"] = r.Y, ["x2"] = x2, ["y2"] = y2,
        };
        obj["points"] = new JsonArray(Point(r.X, r.Y), Point(x2, r.Y), Point(x2, y2), Point(r.X, y2));
        obj["transform"] = Identity();
        obj["transformInverse"] = Identity();
    }

    /// <summary>The geometry attributes of a shape placed at r, for a mod-obj.</summary>
    public static (string Attr, JsonNode? Val)[] Placed(Rect r)
    {
        var obj = new JsonObject { ["x"] = r.X, ["y"] = r.Y, ["width"] = r.Width, ["height"] = r.Height };
        AddGeometry(obj, r);
        return [("x", obj["x"]!.DeepClone()), ("y", obj["y"]!.DeepClone()), ("width", obj["width"]!.DeepClone()),
            ("height", obj["height"]!.DeepClone()), ("selrect", obj["selrect"]!.DeepClone()), ("points", obj["points"]!.DeepClone())];
    }

    /// <summary>The geometry attributes of a shape moved by dx, dy, whatever its form, for a mod-obj.</summary>
    public static (string Attr, JsonNode? Val)[] Moved(JsonObject shape, double dx, double dy)
    {
        static double D(JsonNode? n) => n?.GetValue<double>() ?? 0;
        var sets = new List<(string, JsonNode?)> { ("x", D(shape["x"]) + dx), ("y", D(shape["y"]) + dy) };
        if (shape["selrect"] is JsonObject sr)
        {
            var moved = (JsonObject)sr.DeepClone();
            foreach (var k in new[] { "x", "x1", "x2" }) if (moved[k] is not null) moved[k] = D(moved[k]) + dx;
            foreach (var k in new[] { "y", "y1", "y2" }) if (moved[k] is not null) moved[k] = D(moved[k]) + dy;
            sets.Add(("selrect", moved));
        }
        if (shape["points"] is JsonArray pts)
            sets.Add(("points", new JsonArray(pts.Select(p => (JsonNode)Point(D(p?["x"]) + dx, D(p?["y"]) + dy)).ToArray())));
        if (shape["type"]?.GetValue<string>() == "path" && shape["content"] is JsonArray content)
        {
            var old = new Rect(D(shape["x"]), D(shape["y"]), D(shape["width"]), D(shape["height"]));
            sets.Add(("content", Remapped(content, old, old with { X = old.X + dx, Y = old.Y + dy })));
        }
        return sets.ToArray();
    }

    public static JsonArray Remapped(JsonArray content, Rect old, Rect to)
    {
        double sx = to.Width / old.Width, sy = to.Height / old.Height;
        var moved = (JsonArray)content.DeepClone();
        foreach (var p in moved.Select(c => c?["params"]).OfType<JsonObject>())
            foreach (var key in new[] { "x", "c1x", "c2x" })
                if (p[key] is not null) { p[key] = to.X + (p[key]!.GetValue<double>() - old.X) * sx; var y = key.Replace('x', 'y'); p[y] = to.Y + (p[y]!.GetValue<double>() - old.Y) * sy; }
        return moved;
    }

    private static JsonObject Point(double x, double y) => new() { ["x"] = x, ["y"] = y };

    private static JsonObject Identity() =>
        new() { ["a"] = 1, ["b"] = 0, ["c"] = 0, ["d"] = 1, ["e"] = 0, ["f"] = 0 };

    private static JsonArray Fills(string color, double opacity = 1) =>
        new(new JsonObject { ["fillColor"] = color, ["fillOpacity"] = opacity });

    private static JsonArray Fills(Look look)
    {
        if (look.FillGradient is not { } g) return look.FillColor is null ? new JsonArray() : Fills(look.FillColor, look.FillOpacity);
        return new JsonArray(new JsonObject { ["fillColorGradient"] = GradientNode(g), ["fillOpacity"] = 1 });
    }

    private static JsonObject GradientNode(Gradient g)
    {
        var stops = new JsonArray();
        foreach (var (offset, color, opacity) in g.Stops)
            stops.Add(new JsonObject { ["color"] = color, ["opacity"] = opacity, ["offset"] = offset });
        return new JsonObject
        {
            ["type"] = "linear",
            ["startX"] = g.FromX, ["startY"] = g.FromY, ["endX"] = g.ToX, ["endY"] = g.ToY,
            ["width"] = 1,
            ["stops"] = stops,
        };
    }

    private static void AddShadows(JsonObject obj, Look look)
    {
        if (look.Shadows is not { Count: > 0 } shadows) return;
        var array = new JsonArray();
        foreach (var sh in shadows)
            array.Add(new JsonObject
            {
                ["id"] = Guid.NewGuid().ToString(),
                ["style"] = "drop-shadow",
                ["offsetX"] = sh.X,
                ["offsetY"] = sh.Y,
                ["blur"] = sh.Blur,
                ["spread"] = sh.Spread,
                ["hidden"] = false,
                ["color"] = new JsonObject { ["color"] = sh.Color, ["opacity"] = sh.Opacity },
            });
        obj["shadow"] = array;
    }

    private static JsonArray Strokes(Look look)
    {
        if (look.StrokeGradient is { } g)
            return new JsonArray(new JsonObject
            {
                ["strokeColorGradient"] = GradientNode(g),
                ["strokeOpacity"] = 1,
                ["strokeWidth"] = look.StrokeWidth,
                ["strokeStyle"] = "solid",
                ["strokeAlignment"] = look.StrokeAlignment,
            });
        return look.StrokeColor is null
            ? new JsonArray()
            : new JsonArray(new JsonObject
            {
                ["strokeColor"] = look.StrokeColor,
                ["strokeOpacity"] = look.StrokeOpacity,
                ["strokeWidth"] = look.StrokeWidth,
                ["strokeStyle"] = "solid",
                ["strokeAlignment"] = look.StrokeAlignment,
            });
    }

    private static void Tail(JsonObject obj, Look look)
    {
        obj["strokes"] = Strokes(look);
        var radius = look.Radius;
        obj["r1"] = radius?[0] ?? 0;
        obj["r2"] = radius?[1] ?? 0;
        obj["r3"] = radius?[2] ?? 0;
        obj["r4"] = radius?[3] ?? 0;
        if (look.Opacity is { } o) obj["opacity"] = o;
        AddShadows(obj, look);
        AddBackgroundBlur(obj, look);
    }

    private static void AddBackgroundBlur(JsonObject obj, Look look)
    {
        if (look.BackgroundBlur is not { } v) return;
        obj["backgroundBlur"] = new JsonObject
        {
            ["id"] = Guid.NewGuid().ToString(), ["type"] = "background-blur", ["value"] = v, ["hidden"] = false,
        };
    }

    private static JsonObject Change(Guid id, Guid pageId, Guid parentId, JsonObject obj) => new()
    {
        ["type"] = "add-obj",
        ["id"] = id.ToString(),
        ["pageId"] = pageId.ToString(),
        ["frameId"] = FrameOf(parentId).ToString(),
        ["parentId"] = parentId.ToString(),
        ["obj"] = obj,
    };
}
