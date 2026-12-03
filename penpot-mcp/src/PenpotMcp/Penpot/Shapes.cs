using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

public sealed record Rect(double X, double Y, double Width, double Height);

public static class Shapes
{
    public static readonly Guid Root = Guid.Empty;

    public static JsonObject Board(Guid id, Guid pageId, Guid parentId, string name, Rect r, string fill)
    {
        var obj = Base(id, "frame", pageId, parentId, name, r);
        obj["shapes"] = new JsonArray();
        obj["fills"] = Fills(fill);
        Tail(obj);
        obj["hideFillOnExport"] = false;
        return Change(id, pageId, parentId, obj);
    }

    public static JsonObject Rectangle(Guid id, Guid pageId, Guid parentId, string name, Rect r, string fill)
    {
        var obj = Base(id, "rect", pageId, parentId, name, r);
        obj["fills"] = Fills(fill);
        Tail(obj);
        return Change(id, pageId, parentId, obj);
    }

    public static JsonObject Text(Guid id, Guid pageId, Guid parentId, string name, Rect r, string text, int fontSize)
    {
        var obj = Base(id, "text", pageId, parentId, name, r);
        obj["growType"] = "fixed";
        obj["content"] = new JsonObject
        {
            ["type"] = "root",
            ["children"] = new JsonArray(new JsonObject
            {
                ["type"] = "paragraph-set",
                ["children"] = new JsonArray(new JsonObject
                {
                    ["type"] = "paragraph",
                    ["children"] = new JsonArray(new JsonObject
                    {
                        ["text"] = text,
                        ["fontFamily"] = "sourcesanspro",
                        ["fontSize"] = fontSize.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["fontWeight"] = "400",
                        ["fills"] = Fills("#000000"),
                    }),
                }),
            }),
        };
        return Change(id, pageId, parentId, obj);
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

    private static JsonObject Point(double x, double y) => new() { ["x"] = x, ["y"] = y };

    private static JsonObject Identity() =>
        new() { ["a"] = 1, ["b"] = 0, ["c"] = 0, ["d"] = 1, ["e"] = 0, ["f"] = 0 };

    private static JsonArray Fills(string color) =>
        new(new JsonObject { ["fillColor"] = color, ["fillOpacity"] = 1 });

    private static void Tail(JsonObject obj)
    {
        obj["strokes"] = new JsonArray();
        obj["r1"] = 0;
        obj["r2"] = 0;
        obj["r3"] = 0;
        obj["r4"] = 0;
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
