using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed record GradientStop(double Offset, string Color);

/// <summary>A linear gradient as the tool receives it: points are fractions of the shape's box, colors #RRGGBB or #AARRGGBB.</summary>
public sealed record GradientSpec(double FromX, double FromY, double ToX, double ToY, IReadOnlyList<GradientStop> Stops);

public sealed record ShadowSpec(double X, double Y, double Blur, string Color, double Spread = 0);

public sealed record ShapeSpec(
    string Kind, string Name, double X, double Y, double Width, double Height,
    string? Inside = null, string? Fill = null, string? Text = null, int? FontSize = null, string? Component = null,
    IReadOnlyList<double>? Radius = null, string? Stroke = null, double? StrokeWidth = null, double? Opacity = null,
    string? Font = null, int? FontWeight = null, string? Glyph = null,
    string? TextAlign = null, string? VerticalAlign = null, IReadOnlyList<ShadowSpec>? Shadows = null,
    GradientSpec? FillGradient = null, GradientSpec? StrokeGradient = null,
    IReadOnlyDictionary<string, string>? Variant = null, double? BackgroundBlur = null, bool Replace = false,
    IReadOnlyDictionary<string, string>? Texts = null, IReadOnlyList<RunSpec>? Runs = null, RepeatSpec? Repeat = null, string? Behind = null, string? StrokeAlign = null,
    string? D = null, string? StrokeCap = null);

/// <summary>A run of a text: its own color, weight or size; what it leaves out comes from the text.</summary>
public sealed record RunSpec(string Text, string? Fill = null, int? FontWeight = null, int? FontSize = null);

/// <summary>Draws a shape Count times, the i-th copy shifted by i*Dx and i*Dy.</summary>
public sealed record RepeatSpec(int Count, double Dx, double Dy);

public sealed class Draw(PenpotApi api, ClientProfile profile)
{
    public const string DefaultBoardFill = "#FFFFFF";
    public const string DefaultRectangleFill = "#B1B2B5";
    public const int DefaultFontSize = 14;
    public const string IconFont = "Segoe Fluent Icons";
    public const int DefaultIconSize = 16;
    public const int DefaultFontWeight = 400;
    public const string DefaultFont = "Segoe UI";

    private static readonly Regex Color = new("^#([0-9A-Fa-f]{2})?[0-9A-Fa-f]{6}$", RegexOptions.Compiled);
    private static readonly Regex GlyphCode = new("^[0-9A-Fa-f]{4,5}$", RegexOptions.Compiled);
    private readonly Workspace _ws = new(api);

    public async Task<string> RunAsync(string application, string page, IReadOnlyList<ShapeSpec> given, CancellationToken ct)
    {
        if (given.Count == 0) throw new ArgumentException("shapes is empty: give at least one shape to draw.");
        var shapes = Repeats.Expand(given);
        var errors = new List<string>();
        foreach (var s in shapes)
        {
            try { Validate(s); }
            catch (ArgumentException e) { errors.Add(e.Message); }
        }
        if (errors.Count > 0) throw Refused(errors);

        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var slot = Workspace.FindPage(app.File.Name, layout, page);
        if (slot.Section == Section.References && profile != ClientProfile.Manager)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} is a reference page: open an exploration for the task and draw there.");
        if (slot.Section != Section.WorkInProgress && slot.Section != Section.References)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} is in {Workspace.SectionWords(slot.Section)}: draw on an exploration page in work in progress.");

        var pageId = slot.Page.Id;
        var objects = file.Objects(pageId);
        var boards = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var ambiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var variantSets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var origins = new Dictionary<Guid, (double X, double Y)>();
        foreach (var (id, shape) in objects)
        {
            if (id == Shapes.Root || Workspace.Str(shape["type"]) != "frame" || Workspace.IsHidden(shape)) continue;
            var n = Workspace.Str(shape["name"]) ?? "";
            if (shape["isVariantContainer"] is JsonValue vc && vc.TryGetValue<bool>(out var isSet) && isSet) variantSets.Add(n);
            if (!boards.TryAdd(n, id)) ambiguous.Add(n);
            origins[id] = (shape["x"]?.GetValue<double>() ?? 0, shape["y"]?.GetValue<double>() ?? 0);
        }
        var topBoards = Workspace.TopBoards(file, pageId);

        // Every shape is checked before anything is drawn: all faults come back at once.
        var known = new HashSet<string>(boards.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var s in shapes)
        {
            if (s.Inside is not null)
            {
                if (!known.Contains(s.Inside))
                    errors.Add($"{Workspace.Q(s.Name)}: no board named {Workspace.Q(s.Inside)} on {Workspace.Q(slot.Page.Name)}. " +
                               $"Boards: {Workspace.Names(known)}. Draw the board first, in this call or an earlier one.");
                else if (variantSets.Contains(s.Inside))
                    errors.Add($"{Workspace.Q(s.Name)}: {Workspace.Q(s.Inside)} is a variant set: draw inside one of its variants, or make a new variant set.");
                else if (ambiguous.Contains(s.Inside))
                    errors.Add($"{Workspace.Q(s.Name)}: several boards of {Workspace.Q(slot.Page.Name)} are named {Workspace.Q(s.Inside)}: draw in a board with a unique name.");
            }
            if (s.Kind == "board") known.Add(s.Name);
        }

        TeamFonts? fonts = null;
        var prepared = new TeamFont?[shapes.Count];
        var runFonts = new TeamFont?[shapes.Count][];
        Library? library = null;
        var components = new FoundComponent?[shapes.Count];
        for (var i = 0; i < shapes.Count; i++)
        {
            var s = shapes[i];
            try
            {
                if (NeedsFont(s)) fonts ??= await LoadFontsAsync(api, file.Id, ct);
                if (s.Kind == "icon") prepared[i] = fonts!.Find(IconFont, DefaultFontWeight);
                else if (s.Kind == "text")
                {
                    var family = s.Font ?? (fonts!.Has(DefaultFont) ? DefaultFont : null);
                    if (family is null && (s.FontWeight is not null || s.Runs?.Any(run => run.FontWeight is not null) == true))
                        throw new InvalidOperationException($"font_weight needs a font: give font too, or omit font_weight ({Workspace.Q(DefaultFont)} is not in the Penpot team).");
                    if (family is not null) prepared[i] = fonts!.Find(family, s.FontWeight ?? DefaultFontWeight);
                    if (s.Runs is not null && family is not null)
                        runFonts[i] = s.Runs.Select(run => fonts!.Find(family, run.FontWeight ?? s.FontWeight ?? DefaultFontWeight)).ToArray();
                }
                if (s.Kind == "component")
                {
                    library ??= await LoadLibraryAsync(file.Id, ct);
                    components[i] = library.Find(s.Component!, s.Variant);
                }
            }
            catch (InvalidOperationException e) { errors.Add($"{Workspace.Q(s.Name)}: {e.Message}"); }
        }
        if (errors.Count > 0) throw new InvalidOperationException(Refused(errors).Message);

        var changes = new List<JsonObject>();
        var lines = new List<string>();
        var stacks = new Dictionary<Guid, List<(string Name, bool Hidden)>>();
        List<(string Name, bool Hidden)> StackOf(Guid parentId)
        {
            if (stacks.TryGetValue(parentId, out var known)) return known;
            var kids = objects.TryGetValue(parentId, out var p) && p["shapes"] is JsonArray a ? a : [];
            return stacks[parentId] = kids.Select(k => Guid.TryParse(Workspace.Str(k), out var kid) && objects.TryGetValue(kid, out var o)
                ? (Workspace.Str(o["name"]) ?? "", Workspace.IsHidden(o)) : ("", true)).ToList();
        }
        for (var index = 0; index < shapes.Count; index++)
        {
            var s = shapes[index];
            var parent = Shapes.Root;
            var (ox, oy) = (0.0, 0.0);
            if (s.Inside is not null)
            {
                parent = boards[s.Inside];
                (ox, oy) = origins[parent];
            }
            var id = Guid.NewGuid();
            var rect = new Rect(ox + s.X, oy + s.Y, s.Width, s.Height);
            double w = s.Width, h = s.Height;
            var where = s.Inside is null ? "" : $" in {Workspace.Q(s.Inside)}";
            if (s.Replace && s.Inside is not null && objects.ContainsKey(parent))
                foreach (var (oldId, _) in ChangeShapes.Within(objects, parent)
                             .Where(kv => !Workspace.IsHidden(kv.Value) && PlainText.Same(Workspace.Str(kv.Value["name"]) ?? "", s.Name)).ToList())
                {
                    var hiddenName = Workspace.ReplacedName(s.Name);
                    changes.Add(ComponentChanges.ModObj(oldId, pageId, ("hidden", true), ("name", hiddenName)));
                    lines.Add($"{Workspace.Q(s.Name)}{where} already there: hidden and renamed {Workspace.Q(hiddenName)}");
                }
            var start = changes.Count;
            switch (s.Kind)
            {
                case "board":
                    if (s.Replace)
                        foreach (var (oldId, _) in topBoards.Where(b => PlainText.Same(b.Name, s.Name)))
                        {
                            var hiddenName = Workspace.ReplacedName(s.Name);
                            changes.Add(ComponentChanges.ModObj(oldId, pageId, ("hidden", true), ("name", hiddenName)));
                            lines.Add($"board {Workspace.Q(s.Name)} already there: hidden and renamed {Workspace.Q(hiddenName)}");
                        }
                    changes.Add(Shapes.Board(id, pageId, parent, s.Name, rect, LookOf(s, DefaultBoardFill)));
                    boards[s.Name] = id;
                    origins[id] = (rect.X, rect.Y);
                    break;
                case "rectangle":
                    changes.Add(Shapes.Rectangle(id, pageId, parent, s.Name, rect, LookOf(s, DefaultRectangleFill)));
                    break;
                case "path":
                {
                    var content = SvgPath.Parse(s.D!, rect.X, rect.Y);
                    var bounds = SvgPath.Bounds(content);
                    var plain = s.Fill is null && s.Stroke is null;
                    var look = LookOf(s with { Stroke = plain ? "#000000" : s.Stroke, StrokeAlign = s.StrokeAlign ?? "center" }, "#000000");
                    changes.Add(Shapes.Path(id, pageId, parent, s.Name, bounds, content, look, s.Fill is not null, s.StrokeCap));
                    (w, h) = (bounds.Width, bounds.Height);
                    break;
                }
                case "ellipse":
                    changes.Add(Shapes.Ellipse(id, pageId, parent, s.Name, rect, LookOf(s, DefaultRectangleFill)));
                    break;
                case "text":
                case "icon":
                {
                    var (color, colorOpacity) = Shapes.ParseColor(s.Fill ?? "#000000");
                    var icon = s.Kind == "icon";
                    var size = s.FontSize ?? (icon ? DefaultIconSize : DefaultFontSize);
                    var text = icon ? char.ConvertFromUtf32(Convert.ToInt32(s.Glyph, 16)) : s.Text ?? string.Concat(s.Runs!.Select(run => run.Text));
                    var runs = s.Runs?.Select((run, k) =>
                    {
                        var (c, o) = run.Fill is null ? (color, colorOpacity) : Shapes.ParseColor(run.Fill);
                        return new TextRun(run.Text, c, o, runFonts[index][k], run.FontSize ?? size);
                    }).ToList();
                    changes.Add(Shapes.Text(id, pageId, parent, s.Name, rect, text, size,
                        color, colorOpacity, prepared[index], s.Opacity, icon, s.TextAlign, s.VerticalAlign, runs));
                    break;
                }
                default:
                {
                    var component = components[index]!;
                    var added = ComponentInstance.Instantiate(pageId, parent, parent, rect.X, rect.Y,
                        component.LibraryId, component.Id, component.Objects, component.MainInstanceId);
                    added[0]["obj"]!["name"] = s.Name;
                    var main = component.Objects[component.MainInstanceId];
                    w = main["width"]!.GetValue<double>();
                    h = main["height"]!.GetValue<double>();
                    var shown = ComponentInstance.Override(added, s.Name, s.Text,
                        s.Glyph is null ? null : char.ConvertFromUtf32(Convert.ToInt32(s.Glyph, 16)), Math.Max(0, s.Width - w), s.Texts);
                    w = Math.Max(w, s.Width);
                    changes.AddRange(added);
                    if (shown.Length > 0) where += $", {shown}";
                    break;
                }
            }
            var stack = StackOf(parent);
            if (s.Behind is null) stack.Add((s.Name, false));
            else
            {
                var sisters = stack.Select((k, i) => (k.Name, k.Hidden, Index: i)).Where(k => !k.Hidden && PlainText.Same(k.Name, s.Behind)).ToList();
                if (sisters.Count != 1)
                {
                    errors.Add($"{Workspace.Q(s.Name)}: {(sisters.Count == 0 ? "no shape" : "several shapes")} named {Workspace.Q(s.Behind)} to go behind{where}. " +
                               $"Shapes: {Workspace.Names(stack.Where(k => !k.Hidden).Select(k => k.Name).Distinct())}.");
                    continue;
                }
                stack.Insert(sisters[0].Index, (s.Name, false));
                changes.Skip(start).First(c => c["type"]!.GetValue<string>() == "add-obj")["index"] = sisters[0].Index;
                where += $", behind {Workspace.Q(s.Behind)}";
            }
            lines.Add($"{s.Kind} {Workspace.Q(s.Name)} at {Num(s.X)},{Num(s.Y)}{where}, {Num(w)}×{Num(h)}");
        }
        if (errors.Count > 0) throw new InvalidOperationException(Refused(errors).Message);

        await api.UpdateFileAsync(file, changes, ct);
        foreach (var main in shapes.Select(s => s.Inside).OfType<string>().Distinct()
                     .Select(inside => boards.TryGetValue(inside, out var b) ? Workspace.MainComponentOf(objects, b) : null)
                     .OfType<string>().Distinct())
            lines.Add($"{Workspace.Q(main)} {Workspace.LibraryUpdateNote}");
        return $"drew {shapes.Count} shapes on {Workspace.Q(slot.Page.Name)}\n" + string.Join("\n", lines);
    }

    private static ArgumentException Refused(IReadOnlyList<string> errors) =>
        new(errors.Count == 1
            ? $"Nothing was drawn. {errors[0]}"
            : $"Nothing was drawn; {errors.Count} shapes need a fix:\n- " + string.Join("\n- ", errors));

    private static string Num(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);

    private static bool NeedsFont(ShapeSpec s) => s.Kind is "icon" or "text";

    private static Look LookOf(ShapeSpec s, string defaultFill)
    {
        var (fill, fillOpacity) = Shapes.ParseColor(s.Fill ?? defaultFill);
        var (stroke, strokeOpacity) = s.Stroke is null ? (null, 1) : Shapes.ParseColor(s.Stroke);
        return new Look(fill, fillOpacity, s.Radius, stroke, strokeOpacity, s.StrokeWidth ?? 1, s.Opacity,
            ToGradient(s.FillGradient), ToGradient(s.StrokeGradient),
            s.Shadows?.Select(sh =>
            {
                var (c, o) = Shapes.ParseColor(sh.Color);
                return new Shadow(sh.X, sh.Y, sh.Blur, sh.Spread, c, o);
            }).ToList(), s.BackgroundBlur, s.StrokeAlign ?? "inner");
    }

    private static Gradient? ToGradient(GradientSpec? g) =>
        g is null ? null : new Gradient(g.FromX, g.FromY, g.ToX, g.ToY,
            g.Stops.Select(st =>
            {
                var (c, o) = Shapes.ParseColor(st.Color);
                return (st.Offset, c, o);
            }).ToList());

    private static string KindWords(string kind) => kind is "ellipse" or "icon" ? $"an {kind}" : $"a {kind}";

    private static void Refuse(ShapeSpec s, string property, string appliesTo) =>
        throw new ArgumentException(
            $"{Workspace.Q(s.Name)} is {KindWords(s.Kind)}: {property} applies to {appliesTo}, omit it.");

    private static void Validate(ShapeSpec s)
    {
        if (s.Kind is not ("board" or "rectangle" or "ellipse" or "text" or "icon" or "component" or "path"))
            throw new ArgumentException($"kind « {s.Kind} » is unknown: use board, rectangle, ellipse, text, icon, component or path.");
        if (string.IsNullOrWhiteSpace(s.Name)) throw new ArgumentException("A shape has no name: give each shape a name.");
        if (s.Kind is "component" or "path" ? !(s.Width >= 0 && s.Height >= 0) : !(s.Width > 0 && s.Height > 0))
            throw new ArgumentException($"{Workspace.Q(s.Name)} has no size: width and height must be above 0" +
                                        (s.Kind == "component" ? ", or omitted to keep the component's size." : "."));
        if (s.Kind == "path")
        {
            if (s.Width > 0 || s.Height > 0) throw new ArgumentException($"{Workspace.Q(s.Name)} is a path: its size comes from d, omit width and height.");
            if (string.IsNullOrWhiteSpace(s.D)) throw new ArgumentException($"{Workspace.Q(s.Name)} is a path without d: give its SVG path with the absolute commands M, L, C, Q, A and Z.");
            try { SvgPath.Parse(s.D, 0, 0); }
            catch (ArgumentException e) { throw new ArgumentException($"{Workspace.Q(s.Name)}: {e.Message}"); }
        }
        else if (s.D is not null) Refuse(s, "d", "a path");
        if (s.StrokeCap is not null)
        {
            if (s.Kind != "path") Refuse(s, "stroke_cap", "a path");
            if (s.StrokeCap is not ("round" or "square"))
                throw new ArgumentException($"stroke_cap « {s.StrokeCap} » of {Workspace.Q(s.Name)} is unknown: use round or square.");
        }

        if (s.Fill is not null)
        {
            if (s.Kind == "component") Refuse(s, "fill", "a board, a rectangle, an ellipse, a path, a text or an icon");
            CheckColor(s, "fill", s.Fill);
        }
        if (s.Radius is not null)
        {
            if (s.Kind is not ("board" or "rectangle")) Refuse(s, "radius", "a board or a rectangle");
            if (s.Radius.Count != 4 || s.Radius.Any(r => r < 0 || double.IsNaN(r)))
                throw new ArgumentException($"radius of {Workspace.Q(s.Name)} must be one number or 4 numbers, each 0 or more: give them and call again.");
        }
        if (s.Stroke is not null)
        {
            if (s.Kind is not ("board" or "rectangle" or "ellipse" or "path")) Refuse(s, "stroke", "a board, a rectangle, an ellipse or a path");
            CheckColor(s, "stroke", s.Stroke);
        }
        const string Boxed = "a board, a rectangle or an ellipse";
        if (s.TextAlign is not null)
        {
            if (s.Kind != "text") Refuse(s, "text_align", "a text");
            if (s.TextAlign is not ("left" or "center" or "right"))
                throw new ArgumentException($"text_align « {s.TextAlign} » of {Workspace.Q(s.Name)} is unknown: use left, center or right.");
        }
        if (s.VerticalAlign is not null)
        {
            if (s.Kind != "text") Refuse(s, "vertical_align", "a text");
            if (s.VerticalAlign is not ("top" or "center" or "bottom"))
                throw new ArgumentException($"vertical_align « {s.VerticalAlign} » of {Workspace.Q(s.Name)} is unknown: use top, center or bottom.");
        }
        if (s.Shadows is not null)
        {
            if (s.Kind is not ("board" or "rectangle" or "ellipse")) Refuse(s, "shadow", Boxed);
            if (s.Shadows.Count is < 1 or > 2)
                throw new ArgumentException($"shadow of {Workspace.Q(s.Name)} must hold 1 or 2 shadows: give them and call again.");
            foreach (var sh in s.Shadows)
            {
                if (!double.IsFinite(sh.X) || !double.IsFinite(sh.Y) || !double.IsFinite(sh.Spread))
                    throw new ArgumentException($"shadow of {Workspace.Q(s.Name)} needs finite numbers for x, y and spread.");
                if (!(sh.Blur >= 0) || !double.IsFinite(sh.Blur))
                    throw new ArgumentException($"shadow blur of {Workspace.Q(s.Name)} must be 0 or more.");
                CheckColor(s, "shadow color", sh.Color);
            }
        }
        if (s.Variant is not null && s.Kind != "component") Refuse(s, "variant", "a component");
        if (s.BackgroundBlur is not null)
        {
            if (s.Kind is not ("board" or "rectangle" or "ellipse")) Refuse(s, "background_blur", Boxed);
            if (!(s.BackgroundBlur > 0) || !double.IsFinite(s.BackgroundBlur.Value))
                throw new ArgumentException($"background_blur of {Workspace.Q(s.Name)} must be above 0.");
        }
        if (s.FillGradient is not null)
        {
            if (s.Kind is not ("board" or "rectangle" or "ellipse")) Refuse(s, "fill_gradient", Boxed);
            if (s.Fill is not null)
                throw new ArgumentException($"{Workspace.Q(s.Name)} has fill and fill_gradient: give one of them, not both.");
            CheckGradient(s, "fill_gradient", s.FillGradient);
        }
        if (s.StrokeGradient is not null)
        {
            if (s.Kind is not ("board" or "rectangle" or "ellipse")) Refuse(s, "stroke_gradient", Boxed);
            if (s.Stroke is not null)
                throw new ArgumentException($"{Workspace.Q(s.Name)} has stroke and stroke_gradient: give one of them, not both.");
            CheckGradient(s, "stroke_gradient", s.StrokeGradient);
        }
        if (s.StrokeWidth is not null)
        {
            if (s.Stroke is null && s.StrokeGradient is null)
                throw new ArgumentException($"stroke_width of {Workspace.Q(s.Name)} needs a stroke: give stroke or stroke_gradient too, or omit stroke_width.");
            if (!(s.StrokeWidth > 0))
                throw new ArgumentException($"stroke_width of {Workspace.Q(s.Name)} must be above 0.");
        }
        if (s.StrokeAlign is not null)
        {
            if (s.Stroke is null && s.StrokeGradient is null)
                throw new ArgumentException($"stroke_align of {Workspace.Q(s.Name)} needs a stroke: give stroke or stroke_gradient too, or omit stroke_align.");
            if (s.StrokeAlign is not ("inner" or "center" or "outer"))
                throw new ArgumentException($"stroke_align « {s.StrokeAlign} » of {Workspace.Q(s.Name)} is unknown: use inner, center or outer.");
        }
        if (s.Opacity is not null)
        {
            if (s.Kind == "component")
                throw new ArgumentException($"{Workspace.Q(s.Name)} is a component: opacity cannot be set here, set it on the component's main instead.");
            if (!(s.Opacity >= 0 && s.Opacity <= 1))
                throw new ArgumentException($"opacity of {Workspace.Q(s.Name)} must be from 0 to 1.");
        }
        if (s.Font is not null)
        {
            if (s.Kind != "text") Refuse(s, "font", "a text");
            if (string.IsNullOrWhiteSpace(s.Font)) throw new ArgumentException($"font of {Workspace.Q(s.Name)} is empty: give the family name of a team font.");
        }
        if (s.FontWeight is not null)
        {
            if (s.Kind != "text") Refuse(s, "font_weight", "a text");
            if (s.FontWeight <= 0) throw new ArgumentException($"font_weight of {Workspace.Q(s.Name)} must be above 0.");
        }
        if (s.FontSize is not null)
        {
            if (s.Kind is "text" or "icon" && s.FontSize <= 0)
                throw new ArgumentException($"font_size of {Workspace.Q(s.Name)} must be above 0.");
        }
        if (s.Glyph is not null && s.Kind is not ("icon" or "component")) Refuse(s, "glyph", "an icon or a component");
        if (s.Text is not null && s.Kind is not ("text" or "component" or "icon")) Refuse(s, "text", "a text or a component");
        if (s.Behind is not null && string.IsNullOrWhiteSpace(s.Behind))
            throw new ArgumentException($"behind of {Workspace.Q(s.Name)} is empty: give the name of a shape of the same board.");
        if (s.Replace && s.Kind != "board" && s.Inside is null) Refuse(s, "replace", "a board, or a shape inside a board");
        if (s.Texts is not null && s.Kind != "component") Refuse(s, "texts", "a component");
        if (s.Glyph is not null && s.Kind == "component" && !GlyphCode.IsMatch(s.Glyph))
            throw new ArgumentException($"glyph {Workspace.Q(s.Glyph)} of {Workspace.Q(s.Name)} is not a code point, give 4 or 5 hex digits such as « E713 ».");
        if (s.Runs is not null)
        {
            if (s.Kind != "text") Refuse(s, "runs", "a text");
            if (s.Text is not null) throw new ArgumentException($"{Workspace.Q(s.Name)} has text and runs: give one of them, not both.");
            if (s.Runs.Count == 0 || s.Runs.Any(run => string.IsNullOrEmpty(run.Text)))
                throw new ArgumentException($"runs of {Workspace.Q(s.Name)} need at least one run, each with its text.");
            foreach (var run in s.Runs)
            {
                if (run.Fill is not null) CheckColor(s, "run fill", run.Fill);
                if (run.FontSize is <= 0) throw new ArgumentException($"a run of {Workspace.Q(s.Name)} has a font_size that is not above 0.");
            }
        }
        if (s.Kind == "text" && string.IsNullOrEmpty(s.Text) && s.Runs is null)
            throw new ArgumentException($"{Workspace.Q(s.Name)} is a text without text: give its text, or its runs.");
        if (s.Kind == "icon")
        {
            if (s.Text is not null)
                throw new ArgumentException($"{Workspace.Q(s.Name)} is an icon: it draws its glyph, omit text.");
            if (s.Glyph is null || !GlyphCode.IsMatch(s.Glyph) || Convert.ToInt32(s.Glyph, 16) is >= 0xD800 and <= 0xDFFF)
                throw new ArgumentException(
                    $"{Workspace.Q(s.Name)} is an icon: glyph {Workspace.Q(s.Glyph ?? "")} is not a code point, give 4 or 5 hex digits such as « E713 ».");
        }
        if (s.Kind == "component" && string.IsNullOrWhiteSpace(s.Component))
            throw new ArgumentException($"{Workspace.Q(s.Name)} is a component without component: give the component's name in the design system.");
    }

    private static void CheckGradient(ShapeSpec s, string property, GradientSpec g)
    {
        if (!double.IsFinite(g.FromX) || !double.IsFinite(g.FromY) || !double.IsFinite(g.ToX) || !double.IsFinite(g.ToY))
            throw new ArgumentException($"{property} of {Workspace.Q(s.Name)} needs finite numbers for from and to.");
        if (g.Stops.Count is < 2 or > 8)
            throw new ArgumentException($"{property} of {Workspace.Q(s.Name)} needs 2 to 8 stops: give them and call again.");
        var previous = 0.0;
        foreach (var stop in g.Stops)
        {
            if (!(stop.Offset >= 0 && stop.Offset <= 1))
                throw new ArgumentException($"{property} of {Workspace.Q(s.Name)} has a stop offset outside 0 to 1: keep offsets from 0 to 1.");
            if (stop.Offset < previous)
                throw new ArgumentException($"{property} of {Workspace.Q(s.Name)} has decreasing stop offsets: order the stops by offset.");
            previous = stop.Offset;
            CheckColor(s, property + " stop color", stop.Color);
        }
    }

    private static void CheckColor(ShapeSpec s, string property, string value)
    {
        if (!Color.IsMatch(value))
            throw new ArgumentException($"{property} « {value} » of {Workspace.Q(s.Name)} is not a color: write it as #RRGGBB or #AARRGGBB.");
    }

    internal sealed class TeamFonts(List<(Guid FontId, string Family, int Weight)> rows)
    {
        public bool Has(string family) => rows.Any(r => string.Equals(r.Family, family, StringComparison.OrdinalIgnoreCase));

        public TeamFont Find(string family, int weight)
        {
            var ofFamily = rows.Where(r => string.Equals(r.Family, family, StringComparison.OrdinalIgnoreCase)).ToList();
            if (ofFamily.Count == 0)
            {
                var families = rows.Select(r => r.Family).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                throw new InvalidOperationException(
                    $"No font named {Workspace.Q(family)} is uploaded to the Penpot team. Team fonts: {Workspace.Names(families)}. " +
                    "Ask the person to upload it in Penpot, then call again.");
            }
            var hit = ofFamily.FirstOrDefault(r => r.Weight == weight);
            if (hit.Family is null)
                throw new InvalidOperationException(
                    $"The font {Workspace.Q(ofFamily[0].Family)} has no weight {weight} in the Penpot team. " +
                    $"Weights: {string.Join(", ", ofFamily.Select(r => r.Weight).Distinct().Order())}. " +
                    "Ask the person to upload that weight in Penpot, or use another one, then call again.");
            return new TeamFont(hit.FontId, hit.Family, hit.Weight);
        }
    }

    internal static async Task<TeamFonts> LoadFontsAsync(PenpotApi api, Guid fileId, CancellationToken ct)
    {
        var reply = await api.CallAsync("get-font-variants", new JsonObject { ["fileId"] = fileId.ToString() }, ct) as JsonArray
                    ?? new JsonArray();
        var rows = new List<(Guid, string, int)>();
        foreach (var node in reply)
        {
            if (node is not JsonObject v) continue;
            var style = Workspace.Str(v["fontStyle"]);
            if (style is not null && style != "normal") continue;
            var family = Workspace.Str(v["fontFamily"]);
            var idText = Workspace.Str(v["fontId"]);
            if (family is null || !Guid.TryParse(idText, out var fontId)) continue;
            if (!int.TryParse(v["fontWeight"]?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var weight)) continue;
            rows.Add((fontId, family, weight));
        }
        return new TeamFonts(rows);
    }

    private sealed record FoundComponent(
        Guid LibraryId, Guid Id, Guid MainInstanceId, IReadOnlyDictionary<Guid, JsonObject> Objects);

    private sealed class Library(List<(Guid LibraryId, string LibraryName, PenpotFile File, JsonObject Components)> libs)
    {
        public FoundComponent Find(string name, IReadOnlyDictionary<string, string>? variant)
        {
            var candidates = new List<(Guid LibraryId, PenpotFile File, string Key, JsonObject C)>();
            foreach (var (libraryId, _, file, components) in libs)
                foreach (var (key, value) in components)
                {
                    if (value is not JsonObject c || c["deleted"] is JsonValue d && d.TryGetValue<bool>(out var gone) && gone) continue;
                    if (!string.Equals(ComponentChanges.FullName(Workspace.Str(c["path"]), Workspace.Str(c["name"])), name, StringComparison.OrdinalIgnoreCase)) continue;
                    candidates.Add((libraryId, file, key, c));
                }
            if (candidates.Count == 0)
            {
                var known = libs.SelectMany(l => l.Components).Select(kv => ComponentChanges.FullName(Workspace.Str(kv.Value?["path"]), Workspace.Str(kv.Value?["name"]))).Distinct();
                throw new InvalidOperationException(
                    $"The design system has no component named {Workspace.Q(name)}. Components: {Workspace.Names(known)}.");
            }
            var variants = candidates.Where(k => k.C["variantId"] is not null).ToList();
            if (variants.Count == 0)
            {
                if (variant is not null)
                    throw new InvalidOperationException($"{Workspace.Q(name)} is not a variant set: omit variant.");
                return Found(candidates[0]);
            }
            var lines = string.Join("\n", variants.Select(k => ComponentChanges.DescribeVariant(k.C)));
            if (variant is null)
                throw new InvalidOperationException(
                    $"{Workspace.Q(name)} is a variant set: give variant, one of\n{lines}");
            var given = variant.ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Trim());
            var hits = variants.Where(k =>
            {
                var props = ComponentChanges.VariantProperties(k.C);
                return props.Count == given.Count && given.All(g =>
                    props.TryGetValue(g.Key, out var v) && string.Equals(v, g.Value, StringComparison.OrdinalIgnoreCase));
            }).ToList();
            if (hits.Count != 1)
                throw new InvalidOperationException(
                    $"No single variant of {Workspace.Q(name)} has {Workspace.Q(string.Join(", ", given.Select(g => $"{g.Key}={g.Value}")))}: give every property of one of\n{lines}");
            return Found(hits[0]);

            static FoundComponent Found((Guid LibraryId, PenpotFile File, string Key, JsonObject C) k)
            {
                var pageId = Guid.Parse(Workspace.Str(k.C["mainInstancePage"])!);
                return new FoundComponent(k.LibraryId, Guid.Parse(Workspace.Str(k.C["id"]) ?? k.Key),
                    Guid.Parse(Workspace.Str(k.C["mainInstanceId"])!), k.File.Objects(pageId));
            }
        }

    }

    private async Task<Library> LoadLibraryAsync(Guid fileId, CancellationToken ct)
    {
        var linked = await api.CallAsync("get-file-libraries", new JsonObject { ["fileId"] = fileId.ToString() }, ct) as JsonArray
                     ?? new JsonArray();
        if (linked.Count == 0)
            throw new InvalidOperationException("This file has no design system linked as a library: ask the person to link it, then call again.");
        var libs = new List<(Guid, string, PenpotFile, JsonObject)>();
        foreach (var entry in linked)
        {
            var id = Guid.Parse(Workspace.Str(entry!["id"])!);
            var raw = await api.CallAsync("get-file", new JsonObject { ["id"] = id.ToString() }, ct);
            var components = raw?["data"]?["components"] as JsonObject ?? new JsonObject();
            libs.Add((id, Workspace.Str(entry["name"]) ?? "", PenpotFile.From(raw), components));
        }
        return new Library(libs);
    }
}
