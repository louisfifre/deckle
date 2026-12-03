using System.Text.Json.Nodes;
using PenpotMcp.Penpot;
using PenpotMcp.Work;

namespace PenpotMcp.Tools;

public sealed record ToolContext(PenpotApi Api, IBoardImages Images, bool DrawThroughApi, bool ExportThroughApi);

/// <summary>Builds the descriptors of one profile. The names, parameters and descriptions are the surface the person decided.</summary>
public static class ToolCatalog
{
    public static IReadOnlyList<ToolDescriptor> Build(ClientProfile profile, ToolContext c)
    {
        var tools = new List<ToolDescriptor>
        {
            new("find_designs",
                "Lists the applications, pages and boards whose names contain all these words.",
                Schema(["words"], ("words", Str("Words from the name of an application, a page or a board."))),
                async (a, ct) => new ToolOutput(await new FindDesigns(c.Api).RunAsync(Args.Required(a, "words"), ct)),
                ReadOnly: true),
            new("open_exploration",
                "Opens the exploration page of one Anytype task at the end of work in progress, as a copy of a reference page or empty. When work in progress already has a page of that title, returns it unchanged.",
                Schema(["application", "task_id", "task_title"],
                    ("application", Str("Application file name, as find_designs gives it.")),
                    ("task_id", Str("Anytype id of the task this exploration serves.")),
                    ("task_title", Str("Exact title of the task; it names the page.")),
                    ("reference_page", Str("Reference page to copy. Omit it to start from an empty page."))),
                async (a, ct) => new ToolOutput(await new OpenExploration(c.Api, c.DrawThroughApi).RunAsync(
                    Args.Required(a, "application"), Args.Optional(a, "task_id") ?? "", Args.Required(a, "task_title"),
                    Args.Optional(a, "reference_page"), ct)),
                ReadOnly: false),
        };
        if (c.DrawThroughApi)
            tools.Add(new("draw_shapes",
                profile == ClientProfile.Manager
                    ? "Draws boards, rectangles, ellipses, texts, icons and design-system components on an exploration page, or on a reference page to redo it from the code."
                    : "Draws boards, rectangles, ellipses, texts, icons and design-system components on an exploration page.",
                DrawSchema(),
                async (a, ct) => new ToolOutput(await new Draw(c.Api, profile).RunAsync(
                    Args.Required(a, "application"), Args.Required(a, "page"), ParseShapes(a), ct)),
                ReadOnly: false));
        if (c.DrawThroughApi && profile == ClientProfile.Manager)
            tools.Add(new("make_component",
                "Turns a board of a reference page into a main component of its file, so that draw_shapes can place it by name. The file must be shared as a library.",
                Schema(["application", "page", "board"],
                    ("application", Str("File name, as find_designs gives it.")),
                    ("page", Str("Reference page that holds the board.")),
                    ("board", Str("Board name; « Group / Name » files the component under a group."))),
                async (a, ct) => new ToolOutput(await new MakeComponent(c.Api).RunAsync(
                    Args.Required(a, "application"), Args.Required(a, "page"), Args.Required(a, "board"), ct)),
                ReadOnly: false));
        if (c.ExportThroughApi)
            tools.Add(new("show_boards",
                "Exports one board, or every board of a page, as PNG images to show the person.",
                Schema(["application", "page"],
                    ("application", Str("Application file name, as find_designs gives it.")),
                    ("page", Str("Page name.")),
                    ("board", Str("Board name. Omit it for every board of the page."))),
                async (a, ct) =>
                {
                    var (text, images) = await new ShowBoards(c.Api, c.Images).RunAsync(
                        Args.Required(a, "application"), Args.Required(a, "page"), Args.Optional(a, "board"), ct);
                    return new ToolOutput(text, images);
                },
                ReadOnly: true));
        tools.Add(new("put_in_reference",
            "Copies an exploration page into references, in place of the reference page it replaces or as a new one, once the person has agreed in the conversation. The exploration and the former reference move to the top of archives.",
            Schema(["application", "exploration_page"],
                ("application", Str("Application file name, as find_designs gives it.")),
                ("exploration_page", Str("Exploration page to make the reference.")),
                ("reference_page", Str("Reference page the exploration replaces. Omit it to add the exploration as a new reference page."))),
            async (a, ct) => new ToolOutput(await new PutInReference(c.Api).RunAsync(
                Args.Required(a, "application"), Args.Required(a, "exploration_page"), Args.Optional(a, "reference_page"), ct)),
            ReadOnly: false));
        tools.Add(new("new_application",
            "Creates the file of a new application, once the person asks for it: its section pages, its cover and its link to the design system.",
            Schema(["name", "project", "design_system"],
                ("name", Str("Application name; it names the file.")),
                ("project", Str("Penpot project that holds the application.")),
                ("design_system", Str("File name of the design system to link as a library."))),
            async (a, ct) => new ToolOutput(await new NewApplication(c.Api).RunAsync(
                Args.Required(a, "name"), Args.Required(a, "project"), Args.Required(a, "design_system"), ct)),
            ReadOnly: false));
        return tools;
    }

    private static IReadOnlyList<ShapeSpec> ParseShapes(JsonObject a)
    {
        if (a["shapes"] is not JsonArray array || array.Count == 0)
            throw new ArgumentException("Parameter « shapes » is required and needs at least one shape: give it and call again.");
        var result = new List<ShapeSpec>();
        foreach (var node in array)
        {
            if (node is not JsonObject s) throw new ArgumentException("Each shape must be an object with kind, name, x, y, width and height.");
            var unknown = s.Select(p => p.Key).Except(ShapeProperties).ToList();
            if (unknown.Count > 0)
                throw new ArgumentException($"A shape has unknown properties {string.Join(", ", unknown.Select(u => $"« {u} »"))}: use {string.Join(", ", ShapeProperties)}.");
            result.Add(new ShapeSpec(
                Args.Required(s, "kind"), Args.Required(s, "name"),
                Args.Number(s, "x"), Args.Number(s, "y"), Args.Number(s, "width"), Args.Number(s, "height"),
                Args.Optional(s, "inside"), Args.Optional(s, "fill"), Args.Optional(s, "text"),
                Args.OptionalInt(s, "font_size"), Args.Optional(s, "component"),
                ParseRadius(s), Args.Optional(s, "stroke"), Args.OptionalNumber(s, "stroke_width"),
                Args.OptionalNumber(s, "opacity"), Args.Optional(s, "font"), Args.OptionalInt(s, "font_weight"),
                Args.Optional(s, "glyph")));
        }
        return result;
    }

    private static readonly string[] ShapeProperties =
    [
        "kind", "name", "x", "y", "width", "height", "inside", "fill", "text", "font_size", "component",
        "radius", "stroke", "stroke_width", "opacity", "font", "font_weight", "glyph",
    ];

    /// <summary>One number becomes the four corners; an array must hold exactly 4 numbers (top-left, top-right, bottom-right, bottom-left).</summary>
    private static double[]? ParseRadius(JsonObject s)
    {
        if (!s.TryGetPropertyValue("radius", out var node) || node is null) return null;
        if (node is JsonValue v && v.TryGetValue<double>(out var one)) return [one, one, one, one];
        if (node is JsonArray a && a.Count == 4
            && a.All(n => n is JsonValue x && x.TryGetValue<double>(out _)))
            return a.Select(n => n!.GetValue<double>()).ToArray();
        throw new ArgumentException("Parameter « radius » must be one number or an array of 4 numbers (top-left, top-right, bottom-right, bottom-left): give one and call again.");
    }

    private static JsonObject DrawSchema()
    {
        JsonObject Num(string d) => new() { ["type"] = "number", ["description"] = d };
        var shape = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["kind"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("board", "rectangle", "ellipse", "text", "icon", "component"),
                    ["description"] = "What to draw.",
                },
                ["name"] = Str("Name of the shape."),
                ["x"] = Num("Left edge, in page coordinates."),
                ["y"] = Num("Top edge, in page coordinates."),
                ["width"] = Num("Width in pixels; a component keeps its own size."),
                ["height"] = Num("Height in pixels; a component keeps its own size."),
                ["inside"] = Str("Board that holds the shape; omit for the page itself."),
                ["fill"] = Str("Color as #RRGGBB or #AARRGGBB (alpha first); for a board, a rectangle or an ellipse its fill, for a text or an icon its color."),
                ["text"] = Str("Text of a text shape."),
                ["font_size"] = new JsonObject { ["type"] = "integer", ["description"] = "Font size in pixels, for a text or an icon." },
                ["radius"] = new JsonObject
                {
                    ["oneOf"] = new JsonArray(
                        new JsonObject { ["type"] = "number" },
                        new JsonObject
                        {
                            ["type"] = "array",
                            ["items"] = new JsonObject { ["type"] = "number" },
                            ["minItems"] = 4,
                            ["maxItems"] = 4,
                        }),
                    ["description"] = "Corner radius in pixels, one number or 4 (top-left, top-right, bottom-right, bottom-left), for a board or a rectangle.",
                },
                ["stroke"] = Str("Border color as #RRGGBB or #AARRGGBB, drawn inside a board, a rectangle or an ellipse."),
                ["stroke_width"] = Num("Border width in pixels, above 0, default 1; only with stroke."),
                ["opacity"] = Num("Opacity of the whole shape, from 0 to 1; any kind but component."),
                ["font"] = Str("Family name of a font uploaded to the Penpot team, for a text."),
                ["font_weight"] = new JsonObject { ["type"] = "integer", ["description"] = "Font weight such as 400 or 600, default 400; only with font." },
                ["glyph"] = Str("Unicode code point in hex, 4 or 5 digits such as E713, for an icon."),
                ["component"] = Str("Component name in the design system, for kind component."),
            },
            ["required"] = new JsonArray("kind", "name", "x", "y", "width", "height"),
            ["additionalProperties"] = false,
        };
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["application"] = Str("Application file name, as find_designs gives it."),
                ["page"] = Str("Page name."),
                ["shapes"] = new JsonObject
                {
                    ["type"] = "array",
                    ["minItems"] = 1,
                    ["items"] = shape,
                    ["description"] = "Shapes to draw, in order; a shape can sit inside a board drawn earlier in the same call.",
                },
            },
            ["required"] = new JsonArray("application", "page", "shapes"),
            ["additionalProperties"] = false,
        };
    }

    private static JsonObject Str(string description) => new() { ["type"] = "string", ["description"] = description };

    private static JsonObject Schema(string[] required, params (string Name, JsonObject Schema)[] properties)
    {
        var props = new JsonObject();
        foreach (var (name, schema) in properties) props[name] = schema;
        var req = new JsonArray();
        foreach (var r in required) req.Add(r);
        return new JsonObject { ["type"] = "object", ["properties"] = props, ["required"] = req, ["additionalProperties"] = false };
    }
}
