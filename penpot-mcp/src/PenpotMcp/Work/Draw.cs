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
    string? D = null, string? StrokeCap = null, string? Url = null);

/// <summary>A run of a text: its own color, weight or size; what it leaves out comes from the text.</summary>
public sealed record RunSpec(string Text, string? Fill = null, int? FontWeight = null, int? FontSize = null);

/// <summary>Draws a shape Count times per row over Rows rows, the i-th copy of a row shifted by i*Dx and i*Dy, each row by RowDx and RowDy.</summary>
public sealed record RepeatSpec(int Count, double Dx, double Dy, int Rows = 1, double RowDx = 0, double RowDy = 0,
    IReadOnlyList<string>? Text = null, IReadOnlyList<IReadOnlyDictionary<string, string>>? Texts = null);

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

    internal static bool IsGlyphCode(string code) => code.Length == 0 || GlyphCode.IsMatch(code) && Convert.ToInt32(code, 16) is not (>= 0xD800 and <= 0xDFFF);

    internal static string GlyphOf(string code) => code.Length == 0 ? "" : char.ConvertFromUtf32(Convert.ToInt32(code, 16));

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
        var all = Workspace.VisibleBoards(objects).Select(b => (b.Id, b.Name, b.Path, Drawn: false)).ToList();
        var variantSets = new HashSet<Guid>(all.Where(b => objects[b.Id]["isVariantContainer"] is JsonValue vc && vc.TryGetValue<bool>(out var isSet) && isSet).Select(b => b.Id));
        var origins = all.ToDictionary(b => b.Id, b => (objects[b.Id]["x"]?.GetValue<double>() ?? 0, objects[b.Id]["y"]?.GetValue<double>() ?? 0));
        var topBoards = Workspace.TopBoards(file, pageId);
        var ids = shapes.Select(_ => Guid.NewGuid()).ToArray();
        var parents = new Guid[shapes.Count];

        for (var i = 0; i < shapes.Count; i++)
        {
            var s = shapes[i];
            var parentPath = "";
            if (s.Inside is not null)
            {
                List<(Guid Id, string Name, string Path, bool Drawn)> hits;
                string? failure = null;
                try { hits = Workspace.MatchBoards(file, objects, all, b => b.Id, b => b.Name, b => b.Path, s.Inside); }
                catch (InvalidOperationException e) { (hits, failure) = ([], e.Message); }
                if (hits.Count == 0)
                {
                    hits = Workspace.HiddenMatches(file, objects, s.Inside).Select(b => (b.Id, b.Name, b.Path, false)).ToList();
                    foreach (var h in hits) origins[h.Id] = (objects[h.Id]["x"]?.GetValue<double>() ?? 0, objects[h.Id]["y"]?.GetValue<double>() ?? 0);
                }
                if (hits.Count == 0 && failure is not null)
                {
                    errors.Add($"{Workspace.Q(s.Name)}: {failure}");
                    continue;
                }
                if (hits.Count > 1 && hits.Any(h => h.Drawn)) hits = [hits.Last(h => h.Drawn)];
                var sets = hits.Where(h => variantSets.Contains(h.Id)).ToList();
                var intoSet = s.Kind == "board" && sets.Count == 1;
                if (intoSet) hits = sets;
                if (sets.Count > 0 && !intoSet)
                    errors.Add($"{Workspace.Q(s.Name)}: {Workspace.Q(s.Inside)} is a variant set: draw a board there first (a new variant, then make_component), or draw inside one of its variants, as « Name [Prop=Value] ».");
                else if (hits.Count == 0)
                    errors.Add($"{Workspace.Q(s.Name)}: no board named {Workspace.Q(s.Inside)} on {Workspace.Q(slot.Page.Name)}. " +
                               $"Boards: {Workspace.Names(all.Select(b => b.Path))}. Draw the board first, in this call or an earlier one.");
                else if (hits.Count > 1)
                    errors.Add($"{Workspace.Q(s.Name)}: several boards of {Workspace.Q(slot.Page.Name)} are named {Workspace.Q(s.Inside)}: {Workspace.Names(hits.Select(b => b.Path))}; write Parent/Child to choose.");
                else
                {
                    parents[i] = hits[0].Id;
                    parentPath = hits[0].Path + "/";
                }
            }
            if (s.Kind == "board") all.Add((ids[i], s.Name, parentPath + s.Name, true));
        }

        TeamFonts? fonts = null;
        var prepared = new TeamFont?[shapes.Count];
        var runFonts = new TeamFont?[shapes.Count][];
        Library? library = null;
        var components = new FoundComponent?[shapes.Count];
        var media = new MediaObject?[shapes.Count];
        var uploaded = new Dictionary<string, MediaObject>();
        for (var i = 0; i < shapes.Count; i++)
        {
            var s = shapes[i];
            try
            {
                if (s.Kind == "image")
                {
                    if (!uploaded.TryGetValue(s.Url!, out var known))
                        uploaded[s.Url!] = known = await ImageUpload.UploadAsync(api, file.Id, s.Name, s.Url!, ct);
                    media[i] = known;
                }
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
                    library ??= await Library.LoadAsync(api, file, ct);
                    components[i] = library.Find(s.Component!, s.Variant);
                }
            }
            catch (InvalidOperationException e) { errors.Add($"{Workspace.Q(s.Name)}: {e.Message}"); }
        }
        if (errors.Count > 0) throw new InvalidOperationException(Refused(errors).Message);

        var changes = new List<JsonObject>();
        var lines = new List<string>();
        var pageShapes = new List<(string Name, Rect Box)>();
        static double N(JsonNode? n) => n?.GetValue<double>() ?? 0;
        var pageBoards = topBoards.Select(b => (b.Id, b.Name, Box: new Rect(N(objects[b.Id]["x"]), N(objects[b.Id]["y"]), N(objects[b.Id]["width"]), N(objects[b.Id]["height"])))).ToList();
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
            var parent = parents[index];
            var (ox, oy) = origins.GetValueOrDefault(parent);
            var id = ids[index];
            var rect = new Rect(ox + s.X, oy + s.Y, s.Width, s.Height);
            double w = s.Width, h = s.Height;
            var asked = "";
            var overflows = new List<string>();
            var where = s.Inside is null ? "" : $" in {Workspace.Q(s.Inside)}{Workspace.HiddenWords(objects, parent)}";
            var stack = StackOf(parent);
            if (!s.Replace && stack.Any(k => !k.Hidden && PlainText.Same(k.Name, s.Name)))
            {
                errors.Add($"{Workspace.Q(s.Name)} is already drawn{(s.Inside is null ? " on the page" : where)}: replace redraws it, so set replace on the shape, or give it another name.");
                continue;
            }
            if (s.Replace && s.Inside is not null && objects.ContainsKey(parent))
                foreach (var (oldId, _) in ChangeShapes.Within(objects, parent)
                             .Where(kv => Workspace.Str(kv.Value["parentId"]) == parent.ToString() && !Workspace.IsHidden(kv.Value) && PlainText.Same(Workspace.Str(kv.Value["name"]) ?? "", s.Name)).ToList())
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
                            pageBoards.RemoveAll(b => b.Id == oldId);
                        }
                    if (s.Inside is null) pageBoards.Add((id, s.Name, rect));
                    changes.Add(Shapes.Board(id, pageId, parent, s.Name, rect, LookOf(s, DefaultBoardFill)));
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
                case "image":
                    changes.Add(Shapes.Image(id, pageId, parent, s.Name, rect, media[index]!.Id, media[index]!.Width, media[index]!.Height,
                        media[index]!.MediaType, s.Radius, s.Opacity));
                    break;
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
                    if (!icon && TextFit.Warning((JsonObject)changes[^1]["obj"]!) is { } fit) overflows.Add(fit);
                    break;
                }
                default:
                {
                    var component = components[index]!;
                    var added = ComponentInstance.Instantiate(pageId, parent, parent, rect.X, rect.Y,
                        component.LibraryId, component.Id, component.Objects, component.MainInstanceId);
                    added[0]["obj"]!["name"] = s.Name;
                    var shown = ComponentInstance.Override(added, s.Name, s.Text,
                        s.Glyph is null ? null : GlyphOf(s.Glyph), s.Texts);
                    var boxes = added.Select(a => (Guid.Parse(a["id"]!.GetValue<string>()), (JsonObject)a["obj"]!)).ToList();
                    var resized = ComponentInstance.Resize(boxes, s.Width > 0 ? s.Width : null, s.Height > 0 ? s.Height : null);
                    ComponentInstance.Apply(boxes, resized);
                    overflows.AddRange(ComponentInstance.ChangedTexts(boxes.Select(b => b.Item2)).Select(TextFit.Warning).OfType<string>());
                    (w, h) = (resized.Width, resized.Height);
                    asked = AskedWords(s.Width > 0 ? s.Width : w, s.Height > 0 ? s.Height : h, w, h, resized.Floor);
                    changes.AddRange(added);
                    if (shown.Length > 0) where += $", {shown}";
                    break;
                }
            }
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
            lines.Add($"{s.Kind} {Workspace.Q(s.Name)} at {Num(s.X)},{Num(s.Y)}{where}, {Num(w)}×{Num(h)}{asked}");
            lines.AddRange(overflows);
            if (s.Inside is null && s.Kind is not ("board" or "component")) pageShapes.Add((s.Name, new Rect(rect.X, rect.Y, w, h)));
        }
        foreach (var (name, box) in pageShapes)
            if (pageBoards.FirstOrDefault(b => box.X < b.Box.X + b.Box.Width && b.Box.X < box.X + box.Width && box.Y < b.Box.Y + b.Box.Height && b.Box.Y < box.Y + box.Height) is { Name: not null } over)
                lines.Add($"{Workspace.Q(name)} is drawn on the page, over board {Workspace.Q(over.Name)}; give inside to draw it in the board");
        if (errors.Count > 0) throw new InvalidOperationException(Refused(errors).Message);

        await api.UpdateFileAsync(file, changes, ct);
        foreach (var main in parents.Distinct().Select(p => Workspace.MainComponentOf(objects, p)).OfType<string>().Distinct())
            lines.Add($"{Workspace.Q(main)} {Workspace.LibraryUpdateNote}");
        return $"drew {shapes.Count} shapes on {Workspace.Q(slot.Page.Name)}\n" + string.Join("\n", lines);
    }

    private static ArgumentException Refused(IReadOnlyList<string> errors) =>
        new(errors.Count == 1
            ? $"Nothing was drawn. {errors[0]}"
            : $"Nothing was drawn; {errors.Count} shapes need a fix:\n- " + string.Join("\n- ", errors));

    internal static string AskedWords(double askedWidth, double askedHeight, double width, double height, string? floor = null) =>
        Math.Abs(askedWidth - width) < 0.01 && Math.Abs(askedHeight - height) < 0.01
            ? ""
            : $" (asked {Num(askedWidth)}×{Num(askedHeight)}: its shapes do not fit smaller{(floor is null ? "" : $"; {floor}: hide or narrow it first")})";

    private static string Num(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);

    private static bool NeedsFont(ShapeSpec s) => s.Kind is "icon" or "text";

    private static Look LookOf(ShapeSpec s, string defaultFill)
    {
        var bare = s.Fill is null && s.FillGradient is null && (s.Stroke is not null || s.StrokeGradient is not null);
        var (fill, fillOpacity) = Shapes.ParseColor(s.Fill ?? defaultFill);
        var (stroke, strokeOpacity) = s.Stroke is null ? (null, 1) : Shapes.ParseColor(s.Stroke);
        return new Look(bare ? null : fill, fillOpacity, s.Radius, stroke, strokeOpacity, s.StrokeWidth ?? 1, s.Opacity,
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

    private static string KindWords(string kind) => kind is "ellipse" or "icon" or "image" ? $"an {kind}" : $"a {kind}";

    private static void Refuse(ShapeSpec s, string property, string appliesTo) =>
        throw new ArgumentException(
            $"{Workspace.Q(s.Name)} is {KindWords(s.Kind)}: {property} applies to {appliesTo}, omit it.");

    private static void Validate(ShapeSpec s)
    {
        if (s.Kind is not ("board" or "rectangle" or "ellipse" or "text" or "icon" or "component" or "path" or "image"))
            throw new ArgumentException($"kind « {s.Kind} » is unknown: use board, rectangle, ellipse, text, icon, component, path or image.");
        if (string.IsNullOrWhiteSpace(s.Name)) throw new ArgumentException("A shape has no name: give each shape a name.");
        if (s.Kind is "component" or "path" ? !(s.Width >= 0 && s.Height >= 0) : !(s.Width > 0 && s.Height > 0))
            throw new ArgumentException($"{Workspace.Q(s.Name)} has no size: width and height must be above 0" +
                                        (s.Kind == "component" ? ", or omitted to keep the component's size." : "."));
        if (s.Kind == "image")
        {
            if (string.IsNullOrWhiteSpace(s.Url) || !ImageUpload.IsWebAddress(s.Url))
                throw new ArgumentException($"{Workspace.Q(s.Name)} is an image without a usable url: give an http or https address of a PNG, JPEG, WebP or GIF image.");
            if (s.Fill is not null) Refuse(s, "fill", "a board, a rectangle, an ellipse, a path, a text or an icon");
        }
        else if (s.Url is not null) Refuse(s, "url", "an image");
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
            if (s.Kind is not ("board" or "rectangle" or "image")) Refuse(s, "radius", "a board, a rectangle or an image");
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
            if (s.TextAlign is not ("left" or "center" or "right" or "justify"))
                throw new ArgumentException($"text_align « {s.TextAlign} » of {Workspace.Q(s.Name)} is unknown: use left, center, right or justify.");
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
        if (s.Glyph is not null && s.Kind == "component" && !IsGlyphCode(s.Glyph))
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
}
