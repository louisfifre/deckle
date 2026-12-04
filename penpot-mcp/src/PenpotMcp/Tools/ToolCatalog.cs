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
                "Lists the applications, design systems, pages (with their section), boards and components (with their variants, texts and icon) whose names contain all these words; without words, everything. A page's visible boards come first, then one line that counts its hidden boards (those replace renamed \"(replaced date time)\" in Paris time, or hidden); with hidden true they are listed one by one, marked (hidden). When the full reply would pass about 20 000 characters, it gives instead one line per file (with its page and component counts), one line per component with its variants only (no texts, no notes) and one line per page (with its section and visible board count), then a last line that says so: call it again with words that name a page, a board or a component for the texts, notes and boards.",
                Schema([], ("words", Str("Words from the name of an application, a page, a board or a component. Omit them to list everything.")),
                    ("hidden", new JsonObject { ["type"] = "boolean", ["description"] = "Default false: each page gives its visible boards and one line counting its hidden boards. true lists the hidden boards one by one." })),
                async (a, ct) => new ToolOutput(await new FindDesigns(c.Api).RunAsync(Args.Optional(a, "words"), ct, a["hidden"] is JsonValue hv && hv.TryGetValue<bool>(out var listHidden) && listHidden)),
                ReadOnly: true),
            new("open_exploration",
                "Opens the exploration page of one Anytype task at the end of work in progress, as a copy of a page of the file (a reference page or a work in progress page; the whole page, or only the boards listed) or empty. The reply lists each copied board with its size and place, and says the first free x to the right of them for new boards. When work in progress already has a page of that title, returns it unchanged.",
                Schema(["application", "task_id", "task_title"],
                    ("application", Str("Application file name, as find_designs gives it; when none is exact, the one whose name holds all the words given (case and accents ignored).")),
                    ("task_id", Str("Anytype id of the task this exploration serves.")),
                    ("task_title", Str("Exact title of the task; it names the page.")),
                    ("reference_page", Str("Page to copy: any page of the file, a reference or a work in progress page included. A refusal says which pages were searched. Omit it to start from an empty page.")),
                    ("boards", new JsonObject
                    {
                        ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" },
                        ["description"] = "Top-level boards of that page to copy, with all they hold; omit for the whole page. Needs reference_page.",
                    })),
                async (a, ct) => new ToolOutput(await new OpenExploration(c.Api, c.DrawThroughApi).RunAsync(
                    Args.Required(a, "application"), Args.Optional(a, "task_id") ?? "", Args.Required(a, "task_title"),
                    Args.Optional(a, "reference_page"), ct, ParseNames(a, "boards"))),
                ReadOnly: false),
        };
        if (c.DrawThroughApi)
            tools.Add(new("draw_shapes",
                profile == ClientProfile.Manager
                    ? "Draws boards, rectangles, ellipses, texts, icons, paths, images (kind image, from a url) and design-system components on an exploration page, or on a reference page to redo it from the code." + RepeatWords + ComponentWords + CallWords + TextMetrics
                    : "Draws boards, rectangles, ellipses, texts, icons, paths, images (kind image, from a url) and design-system components on an exploration page." + RepeatWords + ComponentWords + CallWords + TextMetrics,
                DrawSchema(),
                async (a, ct) =>
                {
                    var text = await new Draw(c.Api, profile).RunAsync(Args.Required(a, "application"), Args.Required(a, "page"), ParseShapes(a), ct);
                    if (!(a["show"] is JsonValue sv && sv.TryGetValue<bool>(out var show) && show) || !c.ExportThroughApi) return new ToolOutput(text);
                    var drawn = ParseShapes(a).Where(s => s.Kind == "board" && s.Inside is null).Select(s => s.Name).ToList();
                    var boards = drawn.Count > 0 ? drawn : ParseShapes(a).Select(s => s.Inside).OfType<string>().Distinct().ToList();
                    var images = new List<byte[]>();
                    var lines = new List<string> { text };
                    foreach (var board in boards)
                    {
                        try
                        {
                            var (shown, pngs) = await new ShowBoards(c.Api, c.Images).RunAsync(Args.Required(a, "application"), Args.Required(a, "page"), board, ct);
                            lines.Add(shown);
                            images.AddRange(pngs);
                        }
                        catch (InvalidOperationException e) { lines.Add($"no image of {board}: {e.Message}"); }
                    }
                    return new ToolOutput(string.Join("\n", lines), images);
                },
                ReadOnly: false));
        if (c.DrawThroughApi && profile == ClientProfile.Manager)
            tools.Add(new("make_component",
                "Turns a board of a reference page into a main component of its file, so that draw_shapes can place it by name. The file must be shared as a library. A name a component of the file already has is refused (no second component): change that component in place with draw_shapes inside \"Name [Prop=Value]\" and change_shapes. To add variants to a variant set, draw each as a child board of the set (draw_shapes kind board, inside the set's name, then its shapes inside that new board), then call with board the set and variants the new child boards only: each becomes a variant, the existing ones untouched; a listed board that is a variant already (it carries the set's name) is refused.",
                Schema(["application", "page", "board"],
                    ("application", Str("File name, as find_designs gives it.")),
                    ("page", Str("Reference page that holds the board.")),
                    ("board", Str("Board name; « Group / Name » files the component under a group.")),
                    ("variants", VariantsSchema()),
                    ("note", Str("The component's note: the name of its control in the code, or « écart » with its reason. On a board that is already a component or a variant set, only the note is set."))),
                async (a, ct) => new ToolOutput(await new MakeComponent(c.Api).RunAsync(
                    Args.Required(a, "application"), Args.Required(a, "page"), Args.Required(a, "board"), ParseVariants(a), Args.Optional(a, "note"), ct)),
                ReadOnly: false));
        if (c.DrawThroughApi)
            tools.Add(new("change_shapes",
                "Changes shapes already drawn, found by their board and their name, without drawing the board again: text, font, runs, color, place, size, corners, border, opacity, order, name (rename), text_align (left, center, right or justify, as draw_shapes takes it), variant, texts, glyph, hidden. A font is family, weight and size; runs rewrite a text as runs of its own; order puts a shape in front or at the back of its siblings; hidden hides a shape (nothing is deleted); variant, texts and glyph change a component instance (its variant, its named texts, its icon); glyph also replaces the glyph of a drawn icon, keeping its font, size, color and place; a path moves and stretches with its box, its points with it; and an inner shape of an instance is reached by Instance/Shape; a shape drawn at page level (without inside) is reached with board omitted, looked for among the top-level shapes of the page; an instance nested in another (a toggle in a card) is reached so too, e.g. Card/Interrupteur with variant {\"État\": \"On\"}. show_boards names the shapes of each board. x and y of a shape inside an instance (Instance/Shape) count from the instance's corner, not the board's, and the reply says that frame (at x,y in « Instance »). One change per shape in a call: two explicit names that find the same shape refuse it; when a wildcard (Name*) and an explicit name find the same shape, the explicit change wins for that shape and the wildcard leaves it alone. * matches any characters, so Icon 1* also finds Icon 10: to aim at a set of shapes, use a prefix only they share, or name them one by one. A wildcard also works in the last segment of an instance path (Instance/Name*), reaching the inner shapes of that instance. A name given without a wildcard that no visible shape has takes the one hidden shape that has it (hidden itself, or inside a hidden board, a component main in a hidden variant set for example), and the reply line says « (hidden) » after its name; a visible match always wins, and several hidden ones are refused with their places." + TextMetrics,
                Schema(["application", "page", "changes"],
                    ("application", Str("Application file name, as find_designs gives it; when none is exact, the one whose name holds all the words given (case and accents ignored).")),
                    ("page", Str("Page name; when none is exact, the one page whose name holds all the words given (when several do and only one is outside the archives, that one; otherwise they are refused, each with its section).")),
                    ("changes", new JsonObject
                    {
                        ["type"] = "array", ["minItems"] = 1,
                        ["items"] = new JsonObject
                        {
                            ["type"] = "object", ["additionalProperties"] = false,
                            ["properties"] = new JsonObject
                            {
                                ["board"] = Str("Board that holds the shape: a board of the page itself, or a nested board by its name when only one visible board of the page has it, or Parent/Child, or « Component [Prop=Value, Prop2=Value2] » for the main board of a variant of a variant set (properties as find_designs lists them, case and accents ignored). The shape is looked for inside that board. Omit it for a shape drawn at page level (without inside): it is then looked for among the page's top-level shapes, to hide, move or rename it (give shape)."),
                                ["shape"] = Str("Name of the shape inside the board, at any depth, or Parent/Shape[/...] to choose among shapes of the same name (the board is the top of the path; « Component [Prop=Value]/Shape » reaches a shape of a variant main when board is omitted); « Name* », « *Name » or « Na*me » changes every visible shape whose name matches, * standing for any characters or none, but not what a component instance holds (the instance itself counts; reach an inner shape by Instance/Shape) and not hidden shapes, unless hidden is false; omit it to change the board itself. A hidden copy of the same name does not count when exactly one visible shape has it; several visible ones are refused, with their boards."),
                                ["text"] = Str("New text of a text shape; for a component instance, the text that replaces its label, and an empty text \"\" hides the label (hidden, not deleted; a later text shows it again). A text or texts change keeps the width and place of the label box."),
                                ["runs"] = RunsSchema("For a text, instead of text: rewrites its content as these runs, keeping the shape, its place, box, alignment and color; each run may have its own fill, font_weight or font_size, e.g. a figure in semibold inside a sentence."),
                                ["font_family"] = Str("Family name of a font uploaded to the Penpot team, for every run of a text."),
                                ["font_weight"] = new JsonObject { ["type"] = "integer", ["description"] = "Font weight such as 400 or 600 for every run of a text; the font must have it." },
                                ["font_size"] = new JsonObject { ["type"] = "integer", ["description"] = "Font size in pixels for every run of a text; default of the runs." },
                                ["vertical_align"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("top", "center", "bottom"), ["description"] = "Vertical alignment of a text in its box." },
                                ["text_align"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("left", "center", "right", "justify"), ["description"] = "Horizontal alignment of a text, kept by the other changes of its content." },
                                ["fill"] = Str("New color as #RRGGBB or #AARRGGBB, alpha first, as in XAML; not CSS's #RRGGBBAA; for a text, its color; « none » takes the fills away (no fill)."),
                                ["hidden"] = new JsonObject { ["type"] = "boolean", ["description"] = "true hides the shape, as a removal that keeps it; false shows it again." },
                                ["dx"] = new JsonObject { ["type"] = "number", ["description"] = "Moves the shape right by this much (left if below 0); instead of x." },
                                ["dy"] = new JsonObject { ["type"] = "number", ["description"] = "Moves the shape down by this much (up if below 0); instead of y." },
                                ["x"] = new JsonObject { ["type"] = "number", ["description"] = "New left edge, from the left of the board that holds the shape, as in draw_shapes; for a board on the page itself, page coordinates. What is inside moves with it." },
                                ["y"] = new JsonObject { ["type"] = "number", ["description"] = "New top edge, measured as x." },
                                ["width"] = new JsonObject { ["type"] = "number", ["description"] = "New width; for a text, the width it wraps at. What is inside a board keeps its place and size (only that board's own box changes; if the board sits in a board with an auto layout, Penpot's layout reflows it and its siblings when the file is opened: change the layout board first, or hide the layout); for a component instance, what spans it stretches and the other shapes keep their distance to the nearest edge (the reply says the size drawn when it differs from the one asked)." },
                                ["height"] = new JsonObject { ["type"] = "number", ["description"] = "New height; for a component instance, as width." },
                                ["radius"] = new JsonObject { ["type"] = "number", ["description"] = "Corner radius of a rectangle or a board, all four corners." },
                                ["stroke"] = Str("Border color as #RRGGBB or #AARRGGBB, alpha first, as in XAML; not CSS's #RRGGBBAA, drawn inside the shape unless stroke_align says otherwise; « none » takes the border away."),
                                ["stroke_width"] = new JsonObject { ["type"] = "number", ["description"] = "Border width; with stroke, or on a shape that has a border." },
                                ["opacity"] = new JsonObject { ["type"] = "number", ["description"] = "Opacity of the whole shape, 0 to 1." },
                                ["name"] = Str("Renames the shape found: its new name; refused when a visible shape beside it already has that name."),
                                ["stroke_align"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("inner", "center", "outer"), ["description"] = "Where the border sits on the edge: inner, center or outer; on a shape that has a border, or with stroke." },
                                ["order"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("front", "back"), ["description"] = "Stacking: front puts the shape on top of its siblings, back under all of them." },
                                ["variant"] = new JsonObject
                                {
                                    ["type"] = "object", ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                                    ["description"] = "For a component instance of a variant set: the properties to change, e.g. {\"State\": \"Hover\"}; the others keep their value. The instance becomes the other variant, in the same place and size unless x, y, dx, dy, width or height come with it (the switch is made first, then the new instance is placed and sized), with the texts it had changed; the former instance is hidden and renamed, not deleted. Also on an instance nested in another instance (reached by Instance/Inner), which Penpot records as a swap. Only text, texts, glyph and place or size (x, y, dx, dy, width, height) may come with it.",
                                },
                                ["texts"] = new JsonObject
                                {
                                    ["type"] = "object", ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                                    ["description"] = "For a component instance: new texts by the name of the instance's text, as draw_shapes takes them; a text of an instance nested in it is Inner/Text, e.g. {\"Primary/Label\": \"Save\"}.",
                                },
                                ["glyph"] = Str("The hex code point of the Segoe Fluent Icons glyph that replaces the icon: of a component instance, or of a shape drawn as icon by draw_shapes, which keeps its font, size, color and place."),
                            },
                        },
                    })),
                async (a, ct) => new ToolOutput(await new ChangeShapes(c.Api, profile).RunAsync(
                    Args.Required(a, "application"), Args.Required(a, "page"), ParseChanges(a), ct)),
                ReadOnly: false));
        if (c.ExportThroughApi)
            tools.Add(new("show_boards",
                "Exports one board, or every board of a page, as PNG images to show the person (a whole page shows its visible boards and says how many hidden ones it left out), with the names of the shapes inside each board for change_shapes (for one board, with board, each line also gives the values the shape has: fill, stroke colour and width, radius, and for a text its size, weight and colour, colours as #AARRGGBB), and a line for each text that may wrap past its box (for a whole page, a board whose list would pass about 20 000 characters of reply gets one line with its shape count; ask for it with board). For a large page, call with shapes false (the images and one line per board, no shape lists), then with board for one board's list. A page is drawn board by board: a board that fails or waits too long is named in the reply and the images of the others are kept, and a board over 4096 px on a side is not drawn (the renderer's limit): call with board for its sub-boards (Parent/Child).",
                Schema(["application", "page"],
                    ("application", Str("Application file name, as find_designs gives it; when none is exact, the one whose name holds all the words given (case and accents ignored).")),
                    ("page", Str("Page name; when none is exact, the one page whose name holds all the words given (when several do and only one is outside the archives, that one; otherwise they are refused, each with its section).")),
                    ("board", Str("Board name, a nested board too (its name when only one visible board has it, or Parent/Child, or « Component [Prop=Value] » for the main of a variant of a variant set). Omit it for every top-level board of the page.")),
                    ("shapes", new JsonObject { ["type"] = "boolean", ["description"] = "Default true. false returns the images and one line per board (name, size, place), without the lists of shapes: for a large page, call with shapes false, then with board for one board's list." })),
                async (a, ct) =>
                {
                    var (text, images) = await new ShowBoards(c.Api, c.Images).RunAsync(
                        Args.Required(a, "application"), Args.Required(a, "page"), Args.Optional(a, "board"), ct,
                        !(a["shapes"] is JsonValue sv && sv.TryGetValue<bool>(out var withShapes) && !withShapes));
                    return new ToolOutput(text, images);
                },
                ReadOnly: true));
        if (c.DrawThroughApi)
            tools.Add(new("copy_board",
                "Copies a board, even one nested in another, and all it holds under a new name (name) and place (x, y, inside: top level, or inside a board), to start a variant of a screen from the screen itself; every shape of the source is copied, the hidden ones (and what they hold) staying hidden, and the reply counts them; then change the copy with change_shapes, or draw_shapes with replace.",
                Schema(["application", "page", "board", "name", "x", "y"],
                    ("application", Str("Application file name, as find_designs gives it; when none is exact, the one whose name holds all the words given (case and accents ignored).")),
                    ("page", Str("Exploration page that receives the copy.")),
                    ("board", Str("Board to copy: its name when only one visible board of the page has it, at any depth, or Parent/Child to choose a board nested in another, or « Component [Prop=Value] » for a variant main (which is refused: it holds the main of a component).")),
                    ("name", Str("New name of the copy: the copy takes this name, not the board's, and the place given by x, y and inside.")),
                    ("x", new JsonObject { ["type"] = "number", ["description"] = "Left edge of the copy, in page coordinates; from the left of the board given by inside when there is one." }),
                    ("y", new JsonObject { ["type"] = "number", ["description"] = "Top edge of the copy, in page coordinates; from the top of the board given by inside when there is one." }),
                    ("inside", Str("Board of the receiving page that holds the copy, by name or Parent/Child, or « Component [Prop=Value] » for a variant main; omit it to place the copy at the top level of the page.")),
                    ("from_page", Str("Page that holds the board, if not the same page, e.g. a reference page.")),
                    ("replace", new JsonObject { ["type"] = "boolean", ["description"] = "A board named name already on the page is hidden and renamed, not deleted, and the copy takes its place." })),
                async (a, ct) => new ToolOutput(await new CopyBoard(c.Api, profile).RunAsync(
                    Args.Required(a, "application"), Args.Required(a, "page"), Args.Required(a, "board"), Args.Required(a, "name"),
                    Args.OptionalNumber(a, "x") ?? throw new ArgumentException("Parameter « x » is required."),
                    Args.OptionalNumber(a, "y") ?? throw new ArgumentException("Parameter « y » is required."),
                    Args.Optional(a, "from_page"), a["replace"] is JsonValue rv && rv.TryGetValue<bool>(out var replace) && replace, ct, Args.Optional(a, "inside"))),
                ReadOnly: false));
        tools.Add(new("put_in_reference",
            "Copies an exploration page into references, in place of the reference page it replaces or as a new one, once the person has agreed in the conversation. The exploration and the former reference move to the top of archives.",
            Schema(["application", "exploration_page"],
                ("application", Str("Application file name, as find_designs gives it; when none is exact, the one whose name holds all the words given (case and accents ignored).")),
                ("exploration_page", Str("Exploration page to make the reference.")),
                ("reference_page", Str("Reference page the exploration replaces; if no reference page has this name, the name of the new reference page. Omit it to name the new reference page after the exploration.")),
                ("boards", new JsonObject
                {
                    ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "The boards of the exploration that the person approved; only they go into the reference. Omit for every visible board.",
                })),
            async (a, ct) => new ToolOutput(await new PutInReference(c.Api).RunAsync(
                Args.Required(a, "application"), Args.Required(a, "exploration_page"), Args.Optional(a, "reference_page"),
                ParseNames(a, "boards"), ct)),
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
            if (node is not JsonObject given) throw new ArgumentException("Each shape must be an object with kind, name, x, y, width and height.");
            var unknown = given.Select(p => p.Key).Except(ShapeProperties).ToList();
            if (unknown.Count > 0)
                throw new ArgumentException($"A shape has unknown properties {string.Join(", ", unknown.Select(u => $"« {u} »"))}: use {string.Join(", ", ShapeProperties)}.");
            var s = FoldListsIntoRepeat(given);
            result.Add(new ShapeSpec(
                Args.Required(s, "kind"), Args.Required(s, "name"),
                Args.Number(s, "x"), Args.Number(s, "y"), Size(s, "width"), Size(s, "height"),
                Args.Optional(s, "inside"), Args.Optional(s, "fill"), Args.Optional(s, "text"),
                Args.OptionalInt(s, "font_size"), Args.Optional(s, "component"),
                ParseRadius(s), Args.Optional(s, "stroke"), Args.OptionalNumber(s, "stroke_width"),
                Args.OptionalNumber(s, "opacity"), Args.Optional(s, "font"), Args.OptionalInt(s, "font_weight"),
                Args.Optional(s, "glyph"),
                Args.Optional(s, "text_align"), Args.Optional(s, "vertical_align"), ParseShadows(s),
                ParseGradient(s, "fill_gradient"), ParseGradient(s, "stroke_gradient"),
                ParseVariant(s), Args.OptionalNumber(s, "background_blur"),
                s["replace"] is JsonValue r && r.TryGetValue<bool>(out var replace) && replace,
                ParseMap(s, "texts"),
                ParseRuns(s), ParseRepeat(s), Args.Optional(s, "behind"), Args.Optional(s, "stroke_align"),
                Args.Optional(s, "d"), Args.Optional(s, "stroke_cap"), Args.Optional(s, "url")));
        }
        return result;
    }

    private static JsonObject FoldListsIntoRepeat(JsonObject shape)
    {
        var folded = shape;
        foreach (var key in new[] { "text", "texts" })
        {
            if (shape[key] is not JsonArray list) continue;
            if (shape["repeat"] is not JsonObject repeat || repeat[key] is not null)
                throw new ArgumentException($"Parameter « {key} » of {(shape["name"] is JsonValue n && n.TryGetValue<string>(out var name) ? $"« {name} »" : "a shape")} is a list: a list per copy needs repeat, and goes once, on the shape or in repeat; without repeat give {(key == "text" ? "one text" : "one object of texts by name")}.");
            if (ReferenceEquals(folded, shape)) folded = (JsonObject)shape.DeepClone();
            folded.Remove(key);
            ((JsonObject)folded["repeat"]!)[key] = list.DeepClone();
        }
        return folded;
    }

    private static double Size(JsonObject s, string name) =>
        Args.Optional(s, "kind") is "component" or "path" ? Args.OptionalNumber(s, name) ?? 0 : Args.Number(s, name);

    private static readonly string[] ShapeProperties =
    [
        "kind", "name", "x", "y", "width", "height", "inside", "fill", "text", "font_size", "component",
        "radius", "stroke", "stroke_width", "opacity", "font", "font_weight", "glyph",
        "text_align", "vertical_align", "shadow", "fill_gradient", "stroke_gradient", "variant", "background_blur", "replace", "texts", "runs", "repeat", "behind", "stroke_align", "d", "stroke_cap", "url",
    ];

    private static IReadOnlyList<ShapeChange> ParseChanges(JsonObject a)
    {
        if (a["changes"] is not JsonArray array || array.Count == 0)
            throw new ArgumentException("Parameter « changes » is required and needs at least one change: give it and call again.");
        return array.Select(n => n is JsonObject o
            ? new ShapeChange(Args.Optional(o, "board") ?? "", Args.Optional(o, "shape"), Args.Optional(o, "text"), Args.Optional(o, "fill"),
                o["hidden"] is JsonValue h && h.TryGetValue<bool>(out var hidden) ? hidden : null,
                Args.OptionalNumber(o, "x"), Args.OptionalNumber(o, "y"), Args.OptionalNumber(o, "width"), Args.OptionalNumber(o, "height"),
                Args.OptionalNumber(o, "radius"), Args.Optional(o, "stroke"), Args.OptionalNumber(o, "stroke_width"), Args.OptionalNumber(o, "opacity"),
                Args.OptionalNumber(o, "dx"), Args.OptionalNumber(o, "dy"),
                Args.Optional(o, "font_family"), Args.OptionalInt(o, "font_weight"), Args.OptionalInt(o, "font_size"), ParseRuns(o), Args.Optional(o, "vertical_align"), Args.Optional(o, "order"), Args.Optional(o, "name"), Args.Optional(o, "stroke_align"),
                ParseVariant(o), ParseMap(o, "texts"), Args.Optional(o, "glyph"), Args.Optional(o, "text_align"))
            : throw new ArgumentException("Each change must be an object with board, and what to change: shape, text, runs, font_family, font_weight, font_size, vertical_align, text_align, fill, hidden, x, y, width, height, radius, stroke, stroke_width, opacity, order, name, stroke_align, variant, texts or glyph.")).ToList();
    }

    private static List<string>? ParseNames(JsonObject a, string key) =>
        a[key] is JsonArray chosen
            ? chosen.Select(n => n is JsonValue v && v.TryGetValue<string>(out var b) ? b
                : throw new ArgumentException($"Parameter « {key} » must be a list of board names.")).ToList()
            : null;

    private static Dictionary<string, string>? ParseMap(JsonObject s, string key)
    {
        if (!s.TryGetPropertyValue(key, out var node) || node is null) return null;
        if (node is not JsonObject o) throw new ArgumentException($"Parameter « {key} » must be an object of texts by name: give it and call again.");
        return MapOf(o, key);
    }

    private static Dictionary<string, string> MapOf(JsonObject o, string key)
    {
        var map = new Dictionary<string, string>();
        foreach (var (k, value) in o)
            map[k] = value is JsonValue v && v.TryGetValue<string>(out var text)
                ? text
                : throw new ArgumentException($"{key} « {k} » must be text: give it as text and call again.");
        return map;
    }

    private static Dictionary<string, string>? ParseVariant(JsonObject s)
    {
        if (!s.TryGetPropertyValue("variant", out var node) || node is null) return null;
        if (node is not JsonObject o) throw new ArgumentException("Parameter « variant » must be an object such as {\"State\": \"Hover\"}: give it and call again.");
        var map = new Dictionary<string, string>();
        foreach (var (key, value) in o)
            map[key] = value is JsonValue v && v.TryGetValue<string>(out var text)
                ? text
                : throw new ArgumentException($"variant « {key} » must be text: give it as text and call again.");
        return map;
    }

    private static IReadOnlyList<VariantSpec>? ParseVariants(JsonObject a)
    {
        if (!a.TryGetPropertyValue("variants", out var node) || node is null) return null;
        if (node is not JsonArray array)
            throw new ArgumentException("Parameter « variants » must be an array of {board, properties}: give it and call again.");
        var result = new List<VariantSpec>();
        foreach (var item in array)
        {
            if (item is not JsonObject o) throw new ArgumentException("Each variant must be an object with board and properties.");
            if (o["properties"] is not JsonObject props)
                throw new ArgumentException("Each variant needs properties, an object such as {\"State\": \"Hover\"}: give it and call again.");
            var list = new List<KeyValuePair<string, string>>();
            foreach (var (key, value) in props)
                list.Add(new(key, value is JsonValue v && v.TryGetValue<string>(out var text)
                    ? text
                    : throw new ArgumentException($"Property « {key} » must be text: give it as text and call again.")));
            result.Add(new VariantSpec(Args.Required(o, "board"), list));
        }
        return result;
    }

    private static JsonObject VariantsSchema() => new()
    {
        ["type"] = "array", ["minItems"] = 1, ["maxItems"] = 20,
        ["description"] = "Makes the board a variant set: each listed child board becomes one variant with these properties, e.g. {\"State\": \"Hover\"}. List every child board of a new set; for a set that has variants already, list only the new child boards, each with the same property names as the set.",
        ["items"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["board"] = new JsonObject { ["type"] = "string" },
                ["properties"] = new JsonObject
                {
                    ["type"] = "object", ["minProperties"] = 1,
                    ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                },
            },
            ["required"] = new JsonArray("board", "properties"),
            ["additionalProperties"] = false,
        },
    };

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

    private const string ShadowShape = "Parameter « shadow » must be an array of 1 or 2 objects {x, y, blur, spread (optional), color}: give it and call again.";

    private static ShadowSpec[]? ParseShadows(JsonObject s)
    {
        if (!s.TryGetPropertyValue("shadow", out var node) || node is null) return null;
        if (node is not JsonArray array) throw new ArgumentException(ShadowShape);
        return array.Select(n =>
        {
            if (n is not JsonObject o || o.Select(p => p.Key).Except(["x", "y", "blur", "spread", "color"]).Any())
                throw new ArgumentException(ShadowShape);
            return new ShadowSpec(Args.Number(o, "x"), Args.Number(o, "y"), Args.Number(o, "blur"),
                Args.Required(o, "color"), Args.OptionalNumber(o, "spread") ?? 0);
        }).ToArray();
    }

    private static GradientSpec? ParseGradient(JsonObject s, string name)
    {
        if (!s.TryGetPropertyValue(name, out var node) || node is null) return null;
        var shape = $"Parameter « {name} » must be an object {{from: [x, y], to: [x, y], stops: [{{offset, color}}, ...]}}: give it and call again.";
        if (node is not JsonObject o || o.Select(p => p.Key).Except(["from", "to", "stops"]).Any()
            || o["stops"] is not JsonArray stops)
            throw new ArgumentException(shape);
        double[] Point(string key) =>
            o[key] is JsonArray a && a.Count == 2 && a.All(n => n is JsonValue v && v.TryGetValue<double>(out _))
                ? a.Select(n => n!.GetValue<double>()).ToArray()
                : throw new ArgumentException(shape);
        var from = Point("from");
        var to = Point("to");
        var list = stops.Select(n =>
        {
            if (n is not JsonObject st || st.Select(p => p.Key).Except(["offset", "color"]).Any()) throw new ArgumentException(shape);
            return new GradientStop(Args.Number(st, "offset"), Args.Required(st, "color"));
        }).ToList();
        return new GradientSpec(from[0], from[1], to[0], to[1], list);
    }

    private static JsonObject DrawSchema()
    {
        JsonObject Enum(string d, params string[] values) =>
            new() { ["type"] = "string", ["enum"] = new JsonArray(values.Select(v => (JsonNode)JsonValue.Create(v)!).ToArray()), ["description"] = d };
        JsonObject Obj(JsonObject props, params string[] required) => new()
        {
            ["type"] = "object", ["properties"] = props,
            ["required"] = new JsonArray(required.Select(v => (JsonNode)JsonValue.Create(v)!).ToArray()),
            ["additionalProperties"] = false,
        };
        JsonObject Plain(string type, string? d = null) => d is null ? new() { ["type"] = type } : new() { ["type"] = type, ["description"] = d };
        JsonObject Gradient(string d) => new()
        {
            ["description"] = d,
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["from"] = new JsonObject { ["type"] = "array", ["items"] = Plain("number"), ["minItems"] = 2, ["maxItems"] = 2 },
                ["to"] = new JsonObject { ["type"] = "array", ["items"] = Plain("number"), ["minItems"] = 2, ["maxItems"] = 2 },
                ["stops"] = new JsonObject
                {
                    ["type"] = "array", ["minItems"] = 2, ["maxItems"] = 8,
                    ["items"] = Obj(new JsonObject
                    {
                        ["offset"] = new JsonObject { ["type"] = "number", ["minimum"] = 0, ["maximum"] = 1 },
                        ["color"] = Plain("string", "#RRGGBB or #AARRGGBB, alpha first, as in XAML; not CSS's #RRGGBBAA"),
                    }, "offset", "color"),
                },
            },
            ["required"] = new JsonArray("from", "to", "stops"),
            ["additionalProperties"] = false,
        };
        JsonObject Num(string d) => new() { ["type"] = "number", ["description"] = d };
        var shape = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["kind"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("board", "rectangle", "ellipse", "text", "icon", "component", "path", "image"),
                    ["description"] = "What to draw.",
                },
                ["name"] = Str("Name of the shape."),
                ["x"] = Num("Left edge: in the board given by inside, from its left edge; otherwise in page coordinates."),
                ["y"] = Num("Top edge: in the board given by inside, from its top edge; otherwise in page coordinates."),
                ["width"] = Num("Width in pixels. Required, except for a component: it keeps its own width (omit width). A component takes any width: what spans its width stretches with it, its label stretches, every other shape keeps its distance to the nearest edge; never below what keeps its shapes inside, and the reply then says the width drawn."),
                ["height"] = Num("Height in pixels. Required, except for a component, which keeps its own height (omit height); a component takes any height, its shapes following as for width."),
                ["inside"] = Str("Board that holds the shape, by its name, or Parent/Child[/...] when several boards of the page share the name (copy_board keeps the names of the inner boards); a board drawn earlier in the same call wins a bare name; « Component [Prop=Value] » is the main board of that variant of a variant set (what is drawn there becomes part of the component and reaches its instances once the person accepts the library update in Penpot); « Component » alone, the variant set itself, takes only a shape of kind board: a new child board of the set, to make a variant of with make_component (draw its shapes inside that new board); omit for the page itself."),
                ["fill"] = Str("Color as #RRGGBB or #AARRGGBB, alpha first, as in XAML; not CSS's #RRGGBBAA, alpha first, as in XAML; not CSS's #RRGGBBAA; for a board, a rectangle or an ellipse its fill, for a text or an icon its color. A board, a rectangle or an ellipse with a stroke (or stroke_gradient) and no fill nor fill_gradient has no fill; with neither stroke nor fill it gets the default fill (white for a board, grey for the others)."),
                ["text"] = new JsonObject
                {
                    ["type"] = new JsonArray("string", "array"),
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Text of a text shape; for a component, the text that replaces its label, and an empty text \"\" hides the label (hidden, not deleted). With repeat, a list of texts, one per copy, as repeat.text.",
                },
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
                ["stroke"] = Str("Border color as #RRGGBB or #AARRGGBB, alpha first, as in XAML; not CSS's #RRGGBBAA, drawn inside a board, a rectangle or an ellipse unless stroke_align says otherwise."),
                ["stroke_width"] = Num("Border width in pixels, above 0, default 1; only with stroke or stroke_gradient."),
                ["opacity"] = Num("Opacity of the whole shape and what it holds, from 0 to 1; any kind but component. For a see-through fill alone, give fill as #AARRGGBB instead."),
                ["stroke_align"] = Enum("Where the border sits on the edge: inner (default, inside the shape), center or outer; cells side by side show a doubled line with inner. Only with stroke or stroke_gradient.", "inner", "center", "outer"),
                ["d"] = Str("For a path: its SVG path data, in the shape's own coordinates (x and y place its origin), with the absolute commands M, L, C, Q, A and Z only (Q and A are drawn as cubic curves, Penpot having no others). A ProgressRing is an A arc, a check mark or a chevron an M and two L. Its size is the bounds of the path: omit width and height. Without fill nor stroke it is drawn with a black 1 px stroke, centered."),
                ["url"] = Str("For an image: the http or https address of a PNG, JPEG, WebP or GIF image (at most 10 MB). The image fills the box given by x, y, width and height (cropped to keep its proportions). Penpot fetches it, or the MCP downloads it when Penpot cannot; an address that fails refuses the whole call."),
                ["stroke_cap"] = Enum("For a path: the shape of the ends of its line, round or square.", "round", "square"),
                ["font"] = Str("Family name of a font uploaded to the Penpot team, for a text; without it a text takes Segoe UI when the team has it, else Penpot's default font."),
                ["font_weight"] = new JsonObject { ["type"] = "integer", ["description"] = "Font weight such as 400 or 600, default 400; for a text, with font or when the team has Segoe UI." },
                ["glyph"] = Str("Unicode code point in hex of a Segoe Fluent Icons glyph, for an icon; for a component, the glyph that replaces its icon; \"\" hides the icon of a component (hidden, not deleted), as text \"\" hides its label. Common ones: E700 menu, E710 add, E711 close, E712 more, E713 settings, E715 mail, E721 search, E72A forward, E72B back, E72C refresh, E73E check mark, E74A up, E74D delete, E70F edit, E80F home, E8B7 folder, E838 open folder, E8F4 new folder, E8A5 document, E8C8 copy, E720 microphone, E767 volume, E768 play, E769 pause, E946 info, E7BA warning, E783 error, E734 star, E9D9 diagnostic."),
                ["component"] = Str("Component name in the design system, for kind component; find_designs lists the components and their variants. In a design-system file, the file's own components can be placed as well as those of its libraries."),
                ["runs"] = RunsSchema("For a text, instead of text: runs that follow each other in one line, each with its own fill, font_weight or font_size, e.g. a bold number and its caption."),
                ["repeat"] = new JsonObject
                {
                    ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray("count"),
                    ["description"] = "Draws this shape count times, the i-th copy (from 0) shifted by i*dx and i*dy; the first keeps the name, the others take it followed by a space and their rank (Tile 2, Tile 3...), or continue its number when it ends with one (Site 1 gives Site 2, Site 3). For a board, the shapes listed after it that sit inside it are repeated with it, each copy whole.",
                    ["properties"] = new JsonObject
                    {
                        ["count"] = new JsonObject { ["type"] = "integer", ["minimum"] = 2, ["maximum"] = 50 },
                        ["dx"] = Num("Shift to the right between two copies, default 0."),
                        ["dy"] = Num("Shift downwards between two copies, default 0."),
                        ["rows"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 50, ["description"] = "Rows of count copies each, default 1; names rank in reading order." },
                        ["row_dx"] = Num("Shift to the right between two rows, default 0."),
                        ["row_dy"] = Num("Shift downwards between two rows."),
                        ["text"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["description"] = "One text per copy, in reading order (count times rows entries, else the call is refused): each sets that copy's text as the shape's own text does, a text shape's content or a component's label." },
                        ["texts"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "object", ["additionalProperties"] = new JsonObject { ["type"] = "string" } }, ["description"] = "One object of named texts per copy, in reading order (count times rows entries, else the call is refused): each is applied as the shape's own texts is on a component." },
                    },
                },
                ["behind"] = Str("Name of a shape of the same board (or of the page) that this shape goes just under; without it a shape sits on top of the ones drawn before. Draw a card before its icon, or give behind."),
                ["texts"] = new JsonObject
                {
                    ["type"] = new JsonArray("object", "array"),
                    ["items"] = new JsonObject { ["type"] = "object", ["additionalProperties"] = new JsonObject { ["type"] = "string" } },
                    ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "For a component, new texts by the name of the component's text, e.g. {\"Titre\": \"Erreur\", \"Message\": \"Le dossier n'a pas pu être ajouté.\"}; a text of an instance nested in the component is Inner/Text, e.g. {\"Primary/Label\": \"Save\"} for a dialog's button; find_designs lists each component's texts, nested ones as Inner/Text. With repeat, a list of such objects, one per copy, as repeat.texts.",
                },
                ["replace"] = new JsonObject { ["type"] = "boolean", ["description"] = "A board or shape of that name already there (on the page for a board drawn on the page, inside the board for a shape with inside) is hidden and renamed, not deleted, and this one takes its place. Without replace, a shape whose name a visible shape of the same board (or of the page) already has is refused as already drawn, so that a redraw after a lost reply makes no double." },
                ["variant"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "For a variant set, the property values of the variant to place, e.g. {\"State\": \"Hover\"}.",
                },
                ["background_blur"] = new JsonObject
                {
                    ["type"] = "number", ["exclusiveMinimum"] = 0,
                    ["description"] = "Blurs what lies under the shape, in pixels. For Acrylic or Mica, prefer a flat fill with WinUI's alpha; add this only to show the blur.",
                },
                ["text_align"] = Enum("Horizontal alignment of a text.", "left", "center", "right", "justify"),
                ["vertical_align"] = Enum("Vertical alignment of a text in its box.", "top", "center", "bottom"),
                ["shadow"] = new JsonObject
                {
                    ["type"] = "array", ["minItems"] = 1, ["maxItems"] = 2,
                    ["items"] = Obj(new JsonObject
                    {
                        ["x"] = Plain("number"), ["y"] = Plain("number"),
                        ["blur"] = new JsonObject { ["type"] = "number", ["minimum"] = 0 },
                        ["spread"] = Plain("number", "Default 0."),
                        ["color"] = Plain("string", "#RRGGBB or #AARRGGBB, alpha first, as in XAML; not CSS's #RRGGBBAA"),
                    }, "x", "y", "blur", "color"),
                    ["description"] = "1 or 2 drop shadows, for a board, a rectangle or an ellipse.",
                },
                ["fill_gradient"] = Gradient("Linear gradient fill for a board, a rectangle or an ellipse, instead of fill; points are fractions of the shape's box; divide XAML Absolute pixels by the width or height."),
                ["stroke_gradient"] = Gradient("Linear gradient border for a board, a rectangle or an ellipse, instead of stroke; points are fractions of the shape's box; divide XAML Absolute pixels by the width or height."),
            },
            ["required"] = new JsonArray("kind", "name", "x", "y"),
            ["additionalProperties"] = false,
        };
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["application"] = Str("Application file name, as find_designs gives it; when none is exact, the one whose name holds all the words given (case and accents ignored)."),
                ["page"] = Str("Page name; when none is exact, the one page whose name holds all the words given (when several do and only one is outside the archives, that one; otherwise they are refused, each with its section)."),
                ["shapes"] = new JsonObject
                {
                    ["type"] = "array",
                    ["minItems"] = 1,
                    ["items"] = shape,
                    ["description"] = "Shapes to draw, in order; a shape can sit inside a board drawn earlier in the same call.",
                },
                ["show"] = new JsonObject
                {
                    ["type"] = "boolean",
                    ["description"] = "true also returns the image of each board drawn on the page itself (or of the boards drawn into), as show_boards does.",
                },
            },
            ["required"] = new JsonArray("application", "page", "shapes"),
            ["additionalProperties"] = false,
        };
    }

    private const string RepeatWords =
        " Per-shape options: inside (the board that holds it), behind (goes just under a sibling), repeat (copies in a line or a grid: count, dx, dy, rows, row_dx, row_dy, text and texts, the last two a list with one entry per copy, given in repeat or, as a list, at the shape's own level when it has repeat; the copies are named Tile, Tile 2, Tile 3, or continue a number, Site 1, Site 2; a repeated board takes along the shapes listed after it that sit inside it), replace (redraws a shape already drawn), stroke_align, path (d) and image (url, with the usual name, opacity, radius and inside). To fill a flyout or a menu with N items: Penpot computes flex layout only in its web client, so this API places shapes by coordinates; draw the flyout board with a height of N times the item height plus its padding, then the item component once with repeat {count N, dy item height} and text per copy (a list of N texts).";

    private const string ComponentWords =
        " find_designs lists each component's texts and its icon (glyph code): a component takes glyph to change its icon (glyph \"\" hides it) and texts {name: text} to change its named texts (a text of a nested instance, a dialog's button for example, is Inner/Text, as find_designs lists it). A component drawn or changed at another size stretches what spans it and its label, keeps a shape centered on it centered (its center within 1 px of the component's on that axis), and keeps any other shape's distance to the nearest edge.";

    private const string CallWords =
        " If the reply is lost (the connection closes during a redeploy), the shape may be drawn anyway: call show_boards on the board, or draw again, a shape already drawn is refused as already drawn, so nothing is doubled." +
        " x and y of a shape inside a board or an instance (inside: Instance) count from that frame's corner, not the page's. A board named by inside that no visible board has is taken when one hidden board (or one inside a hidden board) has the name, and the reply says « (hidden) » after it; several hidden ones are refused with their places. A shape other than a board drawn without inside sits at page level: when its box overlaps a board, the reply says so (« Name » is drawn on the page, over board « B »; give inside to draw it in the board). One faulty shape refuses the whole call, nothing being drawn, and every fault is named: a long call is best split by board, so that a fault costs one board.";

    private const string TextMetrics =
        " A text's glyphs sit by Penpot's own font metrics, so two fonts at the same y and height do not share a baseline: to center a text on a shape, give the text the shape's y and height and vertical_align center, then check with show_boards. A text whose words may wrap to more lines than its box holds is named in the reply, with the lines it may need (an estimate that allows a line 10 % more than the box width); the text and texts set on a component instance are checked the same way.";

    private static JsonObject RunsSchema(string description) => new()
    {
        ["type"] = "array",
        ["minItems"] = 1,
        ["description"] = description,
        ["items"] = new JsonObject
        {
            ["type"] = "object", ["additionalProperties"] = false, ["required"] = new JsonArray("text"),
            ["properties"] = new JsonObject
            {
                ["text"] = new JsonObject { ["type"] = "string" },
                ["fill"] = new JsonObject { ["type"] = "string", ["description"] = "#RRGGBB or #AARRGGBB, alpha first, as in XAML; not CSS's #RRGGBBAA; default the text's fill." },
                ["font_weight"] = new JsonObject { ["type"] = "integer", ["description"] = "Default the text's font_weight; needs the text's font." },
                ["font_size"] = new JsonObject { ["type"] = "integer", ["description"] = "Default the text's font_size." },
            },
        },
    };

    private static RepeatSpec? ParseRepeat(JsonObject s)
    {
        if (!s.TryGetPropertyValue("repeat", out var node) || node is null) return null;
        if (node is not JsonObject o || o.Select(p => p.Key).Except(["count", "dx", "dy", "rows", "row_dx", "row_dy", "text", "texts"]).Any())
            throw new ArgumentException("Parameter « repeat » must be an object {count, dx, dy, rows, row_dx, row_dy, text, texts}: give it and call again.");
        return new RepeatSpec(Args.OptionalInt(o, "count") ?? throw new ArgumentException("repeat needs a count."),
            Args.OptionalNumber(o, "dx") ?? 0, Args.OptionalNumber(o, "dy") ?? 0,
            Args.OptionalInt(o, "rows") ?? 1, Args.OptionalNumber(o, "row_dx") ?? 0, Args.OptionalNumber(o, "row_dy") ?? 0,
            o["text"] is JsonArray t ? t.Select(n => n is JsonValue v && v.TryGetValue<string>(out var x) ? x : throw new ArgumentException("repeat text must be a list of strings.")).ToList() : null,
            o["texts"] is JsonArray ts ? ts.Select(n => n is JsonObject m ? MapOf(m, "texts") : throw new ArgumentException("repeat texts must be a list of objects of texts by name.")).ToList() : null);
    }

    private static IReadOnlyList<RunSpec>? ParseRuns(JsonObject s) =>
        s["runs"] is JsonArray runs
            ? runs.Select(n => n is JsonObject r
                ? new RunSpec(Args.Required(r, "text"), Args.Optional(r, "fill"), Args.OptionalInt(r, "font_weight"), Args.OptionalInt(r, "font_size"))
                : throw new ArgumentException("Each run must be an object with text, and fill, font_weight or font_size.")).ToList()
            : null;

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
