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
                "Lists the applications, pages and boards whose names contain these words, each with its application and its section.",
                Schema(["words"], ("words", Str("Words from an application name, a screen or a task title."))),
                async (a, ct) => new ToolOutput(await new FindDesigns(c.Api).RunAsync(Args.Required(a, "words"), ct)),
                ReadOnly: true),
            new("open_exploration",
                "Opens the exploration page of one Anytype task at the end of work in progress, as a copy of a reference page or empty. When the task already has its page, returns it unchanged.",
                Schema(["application", "task_id", "task_title"],
                    ("application", Str("Application file name, as find_designs gives it.")),
                    ("task_id", Str("Anytype id of the task this exploration serves.")),
                    ("task_title", Str("Exact title of the task; it names the page.")),
                    ("reference_page", Str("Reference page to start from. Omit it for a screen that has no reference yet."))),
                async (a, ct) => new ToolOutput(await new OpenExploration(c.Api, c.DrawThroughApi).RunAsync(
                    Args.Required(a, "application"), Args.Optional(a, "task_id") ?? "", Args.Required(a, "task_title"),
                    Args.Optional(a, "reference_page"), ct)),
                ReadOnly: false),
        };
        if (c.DrawThroughApi)
            tools.Add(new("draw",
                profile == ClientProfile.Manager
                    ? "Draws boards, rectangles, texts and design-system components on an exploration page, or on a reference page to redo it from the code."
                    : "Draws boards, rectangles, texts and design-system components on an exploration page.",
                DrawSchema(),
                async (a, ct) => new ToolOutput(await new Draw(c.Api, profile).RunAsync(
                    Args.Required(a, "application"), Args.Required(a, "page"), ParseShapes(a), ct)),
                ReadOnly: false));
        tools.Add(new("show_boards",
            "Exports one board, or every board of a page, as PNG images to show the person.",
            Schema(["application", "page"],
                ("application", Str("Application file name, as find_designs gives it.")),
                ("page", Str("Page name.")),
                ("board", Str("Board name. Omit it for every board of the page."))),
            async (a, ct) =>
            {
                if (!c.ExportThroughApi)
                    throw new InvalidOperationException(
                        "Images of boards come from export_shape of Penpot's own MCP for now, with the file open in a browser tab.");
                var (text, images) = await new ShowBoards(c.Api, c.Images).RunAsync(
                    Args.Required(a, "application"), Args.Required(a, "page"), Args.Optional(a, "board"), ct);
                return new ToolOutput(text, images);
            },
            ReadOnly: true));
        tools.Add(new("put_in_reference",
            "Makes an exploration the reference, once the person has agreed in the conversation. The exploration and the former reference move to the top of archives; nothing is deleted.",
            Schema(["application", "exploration_page"],
                ("application", Str("Application file name, as find_designs gives it.")),
                ("exploration_page", Str("Exploration page to make the reference.")),
                ("reference_page", Str("Reference page the exploration replaces. Omit it when the exploration adds a new screen."))),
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
                Args.OptionalInt(s, "font_size"), Args.Optional(s, "component")));
        }
        return result;
    }

    private static readonly string[] ShapeProperties =
        ["kind", "name", "x", "y", "width", "height", "inside", "fill", "text", "font_size", "component"];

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
                    ["enum"] = new JsonArray("board", "rectangle", "text", "component"),
                    ["description"] = "What to draw.",
                },
                ["name"] = Str("Name of the shape."),
                ["x"] = Num("Left edge, in page coordinates."),
                ["y"] = Num("Top edge, in page coordinates."),
                ["width"] = Num("Width in pixels."),
                ["height"] = Num("Height in pixels."),
                ["inside"] = Str("Board that holds the shape; omit for the page itself."),
                ["fill"] = Str("Fill color as #RRGGBB."),
                ["text"] = Str("Text of a text shape."),
                ["font_size"] = new JsonObject { ["type"] = "integer", ["description"] = "Font size of a text shape, in pixels." },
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
