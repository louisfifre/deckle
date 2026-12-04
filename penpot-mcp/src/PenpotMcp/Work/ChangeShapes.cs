using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>One change to a shape already drawn: its text, font, color, place, size, corners, border or opacity, or hiding it; for a component instance, its variant, texts or icon. Nothing is deleted.</summary>
public sealed record ShapeChange(string Board, string? Shape = null, string? Text = null, string? Fill = null, bool? Hidden = null,
    double? X = null, double? Y = null, double? Width = null, double? Height = null,
    double? Radius = null, string? Stroke = null, double? StrokeWidth = null, double? Opacity = null,
    double? Dx = null, double? Dy = null,
    string? FontFamily = null, int? FontWeight = null, int? FontSize = null, IReadOnlyList<RunSpec>? Runs = null, string? VerticalAlign = null, string? Order = null, string? Name = null, string? StrokeAlign = null,
    IReadOnlyDictionary<string, string>? Variant = null, IReadOnlyDictionary<string, string>? Texts = null, string? Glyph = null, string? TextAlign = null)
{
    public bool Restyles => FontFamily is not null || FontWeight is not null || FontSize is not null || Runs is not null || VerticalAlign is not null || TextAlign is not null;
    public bool Places => X is not null || Y is not null || Width is not null || Height is not null || Dx is not null || Dy is not null;
    public bool OfInstance => Variant is not null || Texts is not null || Glyph is not null;
    public bool Styles => Radius is not null || Stroke is not null || StrokeWidth is not null || Opacity is not null || StrokeAlign is not null;
}

/// <summary>
/// Changes shapes already drawn, found by the name of their top-level board and their own name, so
/// that a fix does not need the whole board drawn again. Hiding stands for removing: the person's
/// rule is that nothing is deleted.
/// </summary>
public sealed class ChangeShapes(PenpotApi api, ClientProfile profile)
{
    private readonly Workspace _ws = new(api);

    public async Task<string> RunAsync(string application, string page, IReadOnlyList<ShapeChange> changes, CancellationToken ct)
    {
        if (changes.Count == 0) throw new ArgumentException("changes is empty: give at least one change.");
        foreach (var c in changes)
        {
            if (c.Text is null && c.Fill is null && c.Hidden is null && c.Order is null && c.Name is null && !c.Places && !c.Styles && !c.Restyles && !c.OfInstance)
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} changes nothing: give text, runs, font_family, font_weight, font_size, vertical_align, text_align, fill, hidden, x, y, width, height, radius, stroke, stroke_width, opacity, order, name, stroke_align, variant, texts or glyph.");
            if ((c.X is not null && c.Dx is not null) || (c.Y is not null && c.Dy is not null))
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} has x with dx or y with dy: give one of each pair.");
            if (string.IsNullOrWhiteSpace(c.Board) && c.Shape is null)
                throw new ArgumentException("A change without board needs shape: give board, or the name of a shape drawn at page level.");
            if (c.Radius is < 0 || c.StrokeWidth is <= 0 || c.Opacity is < 0 or > 1)
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} needs radius at 0 or more, stroke_width above 0 and opacity from 0 to 1.");
            if (c.Stroke is not null && c.Stroke != "none") Shapes.ParseColor(c.Stroke);
            if (c.Width is <= 0 || c.Height is <= 0)
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} has a width or height that is not above 0.");
            if (c.Fill is not null && c.Fill != "none") Shapes.ParseColor(c.Fill);
            var who = Workspace.Q(c.Shape ?? c.Board);
            if (c.Fill == "none" && c.Runs is not null) throw new ArgumentException($"The change of {who} has runs and fill none: give each run its own fill, or omit runs.");
            if (c.Runs is not null && c.Text is not null) throw new ArgumentException($"The change of {who} has text and runs: give one of them, not both.");
            if (c.Runs is not null && (c.Runs.Count == 0 || c.Runs.Any(r => string.IsNullOrEmpty(r.Text))))
                throw new ArgumentException($"runs of {who} need at least one run, each with its text.");
            if (c.Runs?.Any(r => r.Fill is not null) == true) foreach (var r in c.Runs.Where(r => r.Fill is not null)) Shapes.ParseColor(r.Fill!);
            if (c.FontFamily is not null && string.IsNullOrWhiteSpace(c.FontFamily)) throw new ArgumentException($"font_family of {who} is empty: give the family name of a team font.");
            if (c.FontWeight is <= 0 || c.FontSize is <= 0 || c.Runs?.Any(r => r.FontWeight is <= 0 || r.FontSize is <= 0) == true)
                throw new ArgumentException($"font_weight and font_size of {who} must be above 0.");
            if (c.StrokeAlign is not null and not ("inner" or "center" or "outer"))
                throw new ArgumentException($"stroke_align « {c.StrokeAlign} » of {who} is unknown: use inner, center or outer.");
            if (c.Name is not null && string.IsNullOrWhiteSpace(c.Name))
                throw new ArgumentException($"name of {who} is empty: give the new name.");
            if (c.Glyph is not null && !Draw.IsGlyphCode(c.Glyph))
                throw new ArgumentException($"glyph {Workspace.Q(c.Glyph)} of {who} is not a code point, give 4 or 5 hex digits such as « E713 ».");
            if (c.Order is not null and not ("front" or "back"))
                throw new ArgumentException($"order « {c.Order} » of {who} is unknown: use front or back.");
            if (c.TextAlign is not null and not ("left" or "center" or "right" or "justify"))
                throw new ArgumentException($"text_align « {c.TextAlign} » of {who} is unknown: use left, center, right or justify.");
            if (c.VerticalAlign is not null and not ("top" or "center" or "bottom"))
                throw new ArgumentException($"vertical_align « {c.VerticalAlign} » of {who} is unknown: use top, center or bottom.");
        }

        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var slot = Workspace.FindPage(app.File.Name, layout, page);
        if (slot.Section == Section.References && profile != ClientProfile.Manager)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} is a reference page: open an exploration for the task and change it there.");
        if (slot.Section != Section.WorkInProgress && slot.Section != Section.References)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} is in {Workspace.SectionWords(slot.Section)}: change shapes on an exploration page in work in progress.");

        var pageId = slot.Page.Id;
        var objects = file.Objects(pageId);
        var boards = Workspace.TopBoards(file, pageId);
        var errors = new List<string>();
        var found = new List<(ShapeChange Change, Guid Id, JsonObject Shape)>();
        var owners = new Dictionary<Guid, int>();
        var explicitOwned = new HashSet<Guid>();
        var position = 0;
        foreach (var (given, at) in changes.Select((x, i) => (x, i + 1)).OrderBy(x => x.x.Shape?.Contains('*') == true ? 1 : 0))
        {
            position = at;
            var c = given;
            try
            {
                if (string.IsNullOrWhiteSpace(c.Board) && c.Shape is not null && Workspace.FindVariantHead(file, objects, c.Shape) is { } head)
                    c = c with { Board = head.Head, Shape = head.Rest };
            }
            catch (InvalidOperationException e)
            {
                errors.Add(e.Message);
                continue;
            }
            var atPage = string.IsNullOrWhiteSpace(c.Board);
            var board = atPage ? [(Shapes.Root, "")] : boards.Where(b => PlainText.Same(b.Name, c.Board)).ToList();
            if (board.Count == 0)
            {
                List<(Guid Id, string Name, string Path)> nested;
                string? failure = null;
                try { nested = Workspace.MatchBoards(file, objects, Workspace.VisibleBoards(objects), b => b.Id, b => b.Name, b => b.Path, c.Board); }
                catch (InvalidOperationException e) { (nested, failure) = ([], e.Message); }
                if (nested.Count == 0) nested = Workspace.HiddenMatches(file, objects, c.Board);
                if (nested.Count == 0 && failure is not null)
                {
                    errors.Add(failure);
                    continue;
                }
                if (nested.Count > 1)
                {
                    errors.Add($"several boards of {Workspace.Q(slot.Page.Name)} are named {In(c)}: {Workspace.Names(nested.Select(b => b.Path))}; write Parent/Child to choose.");
                    continue;
                }
                if (nested.Count == 1) board = [(nested[0].Id, nested[0].Name)];
            }
            if (board.Count != 1)
            {
                errors.Add($"{(board.Count == 0 ? "no board" : "several boards")} named {In(c)} on {Workspace.Q(slot.Page.Name)}. Boards: {Workspace.Names(boards.Select(b => b.Name))}; a nested board is named by its name or Parent/Child.");
                continue;
            }
            if (c.Shape is null)
            {
                Check(c, board[0].Id, objects[board[0].Id]);
                explicitOwned.Add(board[0].Id);
                continue;
            }
            IEnumerable<KeyValuePair<Guid, JsonObject>> Scope() => atPage
                ? Within(objects, Shapes.Root).Where(kv => Workspace.Str(kv.Value["parentId"]) == Shapes.Root.ToString())
                : Within(objects, board[0].Id);
            var star = c.Shape.Contains('*');
            var candidates = Scope()
                .Select(kv => (Id: kv.Key, Shape: kv.Value, Name: Workspace.Str(kv.Value["name"]) ?? "", Path: PathIn(objects, kv.Key, board[0].Id))).ToList();
            List<(Guid Id, JsonObject Shape, string Name, string Path)> hits;
            if (star)
            {
                var stem = PlainText.Of(c.Shape);
                var cut = stem.LastIndexOf('/');
                var wanted = new System.Text.RegularExpressions.Regex("^" + string.Join(".*", stem[(cut + 1)..].Split('*').Select(System.Text.RegularExpressions.Regex.Escape)) + "$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);
                hits = candidates.Where(k => wanted.IsMatch(PlainText.Of(k.Name))
                    && (cut < 0 || (k.Path.Length > k.Name.Length && Workspace.PathEnds(k.Path[..^(k.Name.Length + 1)], stem[..cut])))
                    && !Above(objects, k.Id, board[0].Id).Any(a => IsInstanceRoot(a) && (cut < 0 || !stem[..cut].Split('/').Any(seg => PlainText.Same(seg, Workspace.Str(a["name"]) ?? ""))))
                    && (c.Hidden == false || !Workspace.IsHidden(k.Shape) && !Above(objects, k.Id, board[0].Id).Any(Workspace.IsHidden))).ToList();
                var named = hits.Count;
                hits = hits.Where(k => !explicitOwned.Contains(k.Id)).ToList();
                if (hits.Count == 0 && named > 0) continue;
            }
            else
            {
                hits = Workspace.Match(candidates, k => k.Name, k => k.Path, c.Shape);
                if (c.Hidden != false && hits.Any(k => !Workspace.IsHiddenIn(objects, k.Id))) hits = hits.Where(k => !Workspace.IsHiddenIn(objects, k.Id)).ToList();
            }
            var inside = hits.Select(k => new KeyValuePair<Guid, JsonObject>(k.Id, k.Shape)).ToList();
            if (inside.Count == 0)
            {
                var names = Scope().Select(kv => Workspace.Str(kv.Value["name"]) ?? "").Distinct();
                errors.Add($"no shape named {Workspace.Q(c.Shape)} in {In(c)}. Shapes: {Workspace.Names(names)}.");
                continue;
            }
            if (c.Name is not null && inside.Count > 1)
            {
                errors.Add($"{inside.Count} shapes match {Workspace.Q(c.Shape)} in {In(c)}: a rename takes one shape, not several.");
                continue;
            }
            if (!star && inside.Count > 1)
            {
                errors.Add($"{inside.Count} shapes named {Workspace.Q(c.Shape)} in {In(c)}: {Workspace.Names(hits.Take(10).Select(k => k.Path))}" +
                           $"{(inside.Count > 10 ? " (the first 10)" : "")}; write Parent/Shape to choose, rename them apart, or give « Name* ».");
                continue;
            }
            foreach (var (id, shape) in inside)
            {
                Check(c with { Shape = Workspace.Str(shape["name"]) }, id, shape);
                if (!star) explicitOwned.Add(id);
            }
        }

        void Check(ShapeChange c, Guid id, JsonObject shape)
        {
            var type = Workspace.Str(shape["type"]);
            var isInstance = IsInstanceHead(shape);
            if (!owners.TryAdd(id, position))
                errors.Add($"{Workspace.Q(Workspace.Str(shape["name"]) ?? c.Board)} in {In(c)} is found by changes {owners[id]} and {position} of the list: give one change per shape.");
            else if ((c.Variant is not null || c.Texts is not null) && !isInstance)
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {In(c)} is not a component instance: give variant and texts only to an instance.");
            else if (c.Glyph is not null && !isInstance && !(type == "text" && ComponentInstance.IsGlyphText(shape)))
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {In(c)} is not a component instance and not an icon: give glyph only to an instance or to an icon.");
            else if (c.Glyph is { Length: 0 } && !isInstance)
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {In(c)} is not a component instance: glyph \"\" hides the icon of an instance; to hide an icon shape give hidden.");
            else if (c.Variant is not null && (c.Fill is not null || c.Hidden is not null || c.Order is not null || c.Name is not null || c.Styles || c.Restyles))
                errors.Add($"The change of {Workspace.Q(c.Shape ?? c.Board)} has variant with other changes: a variant takes only text, texts, glyph and place or size (x, y, dx, dy, width, height) with it.");
            else if (((c.Text is not null && !isInstance) || c.Restyles) && type != "text")
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {In(c)} is not a text: give text, runs, font_family, font_weight, font_size and vertical_align only to a text.");
            else if (c.Name is not null && objects.TryGetValue(Guid.TryParse(Workspace.Str(shape["parentId"]), out var parentId) ? parentId : Guid.Empty, out var parent)
                     && (parent["shapes"] as JsonArray ?? []).Select(k => Guid.TryParse(Workspace.Str(k), out var kid) && kid != id && objects.TryGetValue(kid, out var o) ? o : null)
                         .Any(o => o is not null && !Workspace.IsHidden(o) && PlainText.Same(Workspace.Str(o["name"]), c.Name)))
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {In(c)} cannot be renamed {Workspace.Q(c.Name)}: a visible shape beside it already has that name.");
            else if (c.Radius is not null && type is not ("rect" or "frame"))
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {In(c)} is {type}: give radius only to a rectangle or a board.");
            else if ((c.StrokeWidth is not null || c.StrokeAlign is not null) && c.Stroke is null && (shape["strokes"] as JsonArray ?? []).Count == 0)
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {In(c)} has no border: give stroke with stroke_width or stroke_align.");
            else found.Add((c, id, shape));
        }
        if (errors.Count > 0)
            throw new InvalidOperationException(errors.Count == 1
                ? $"Nothing was changed. {errors[0]}"
                : $"Nothing was changed; {errors.Count} changes need a fix:\n- " + string.Join("\n- ", errors));

        for (var i = 0; i < found.Count; i++)
        {
            if (found[i].Change is not { Text: { } newText, Variant: null } || Workspace.Str(found[i].Shape["type"]) != "text") continue;
            var head = found.FindIndex(x => x.Change.Variant is not null && Above(objects, found[i].Id, Shapes.Root).Any(a => Workspace.Str(a["id"]) == x.Id.ToString()));
            if (head < 0) continue;
            var inner = Within(objects, found[head].Id).Select(kv => kv.Value).Prepend(found[head].Shape).ToList();
            var key = ComponentInstance.Keyed(inner).First(k => ReferenceEquals(k.Shape, found[i].Shape)).Key;
            var texts = new Dictionary<string, string>(found[head].Change.Texts ?? new Dictionary<string, string>()) { [key] = newText };
            found[head] = found[head] with { Change = found[head].Change with { Texts = texts } };
            found.RemoveAt(i--);
        }

        var updates = new List<JsonObject>();
        var lines = new List<string>();
        var mains = new List<string>();
        Draw.TeamFonts? fonts = null;
        Library? library = null;
        var shifts = new Dictionary<Guid, (double X, double Y)>();
        var foundIds = found.Select(f => f.Id).ToHashSet();
        foreach (var (original, id, shape) in found.OrderBy(f => Above(objects, f.Id, Shapes.Root).Count(a => foundIds.Contains(Guid.Parse(Workspace.Str(a["id"])!)))).ThenBy(f => owners[f.Id]))
        {
            var c = original;
            if (IsInstanceHead(shape) && (c.Text is not null || c.OfInstance))
            {
                try { library = await ChangeInstanceAsync(c, id, shape, objects, file, pageId, library, updates, lines, shifts, ct); }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException)
                {
                    throw new InvalidOperationException($"Nothing was changed. {Workspace.Q(c.Shape ?? c.Board)} in {In(c)}: {e.Message}");
                }
                c = c with { Text = null, Texts = null, Glyph = null };
                if (c.Variant is not null) c = c with { Variant = null, X = null, Y = null, Dx = null, Dy = null, Width = null, Height = null };
                if (c.Fill is null && c.Hidden is null && c.Order is null && c.Name is null && !c.Places && !c.Styles && !c.Restyles) continue;
            }
            var copy = (JsonObject)shape.DeepClone();
            var sets = new List<(string, JsonNode?)>();
            var said = new List<string>();
            var isText = Workspace.Str(copy["type"]) == "text";
            if (c.Text is not null) { ComponentInstance.SetText(copy, c.Text); said.Add($"text « {c.Text} »"); }
            if (c.Glyph is not null) { ComponentInstance.SetText(copy, Draw.GlyphOf(c.Glyph)); said.Add($"glyph U+{c.Glyph.ToUpperInvariant()}"); }
            if (c.Fill is not null)
            {
                var none = c.Fill == "none";
                var (color, opacity) = none ? ("", 1) : Shapes.ParseColor(c.Fill);
                var fills = none ? new JsonArray() : new JsonArray(new JsonObject { ["fillColor"] = color, ["fillOpacity"] = opacity });
                if (isText && c.Runs is null) ComponentInstance.SetTextFills(copy, fills);
                else sets.Add(("fills", fills));
                said.Add(none ? "no fill" : $"fill {c.Fill}");
            }
            var content = isText && (c.Text is not null || c.Glyph is not null || c.Fill is not null || c.Restyles);
            if (isText && c.Restyles)
            {
                if (c.FontFamily is not null || c.FontWeight is not null || c.Runs is not null)
                    try { fonts ??= await Draw.LoadFontsAsync(api, file.Id, ct); }
                    catch (InvalidOperationException e) { throw new InvalidOperationException($"Nothing was changed. {e.Message}"); }
                try { Restyle(copy, c, fonts); }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException)
                {
                    throw new InvalidOperationException($"Nothing was changed. {Workspace.Q(c.Shape ?? c.Board)} in {In(c)}: {e.Message}");
                }
                said.Add(string.Join(", ", new[]
                {
                    c.Runs is null ? null : $"{c.Runs.Count} runs", c.FontFamily is null ? null : $"font {c.FontFamily}",
                    c.FontWeight is null ? null : $"weight {c.FontWeight}", c.FontSize is null ? null : $"size {c.FontSize}",
                    c.VerticalAlign is null ? null : $"vertical align {c.VerticalAlign}", c.TextAlign is null ? null : $"text align {c.TextAlign}",
                }.OfType<string>()));
            }
            if (content)
            {
                sets.Add(("content", copy["content"]!.DeepClone()));
                sets.Add(("position-data", null));
            }
            if (c.Hidden is { } hidden) { sets.Add(("hidden", hidden ? true : null)); said.Add(hidden ? "hidden" : "shown"); }
            if (c.Radius is { } radius)
            {
                foreach (var corner in new[] { "r1", "r2", "r3", "r4" }) sets.Add((corner, radius));
                said.Add($"radius {Workspace.Num(radius)}");
            }
            if (c.Stroke is not null || c.StrokeWidth is not null || c.StrokeAlign is not null)
            {
                var current = (shape["strokes"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault();
                var width = c.StrokeWidth ?? current?["strokeWidth"]?.GetValue<double>() ?? 1;
                JsonArray strokes;
                if (c.Stroke == "none") strokes = [];
                else if (c.Stroke is null)
                    strokes = new JsonArray((shape["strokes"] as JsonArray)!.OfType<JsonObject>().Select(s =>
                    {
                        var copy = (JsonObject)s.DeepClone();
                        copy["strokeWidth"] = width;
                        if (c.StrokeAlign is not null) copy["strokeAlignment"] = c.StrokeAlign;
                        return (JsonNode)copy;
                    }).ToArray());
                else
                {
                    var (color, opacity) = Shapes.ParseColor(c.Stroke);
                    strokes = new JsonArray(new JsonObject
                    {
                        ["strokeColor"] = color, ["strokeOpacity"] = opacity, ["strokeWidth"] = width,
                        ["strokeStyle"] = "solid", ["strokeAlignment"] = c.StrokeAlign ?? "inner",
                    });
                }
                sets.Add(("strokes", strokes));
                said.Add(c.Stroke == "none" ? "no border" : $"border {c.Stroke ?? "kept"} {Workspace.Num(width)} px{(c.StrokeAlign is null ? "" : $", {c.StrokeAlign}")}");
            }
            if (c.Name is not null) { sets.Add(("name", c.Name)); said.Add($"renamed {Workspace.Q(c.Name)}"); }
            if (c.Opacity is { } layerOpacity) { sets.Add(("opacity", layerOpacity)); said.Add($"opacity {Workspace.Num(layerOpacity)}"); }
            var moved = (X: 0.0, Y: 0.0);
            IReadOnlyDictionary<Guid, Rect> stretched = new Dictionary<Guid, Rect>();
            string? floor = null;
            if (c.Places)
            {
                static double D(JsonNode? n) => n?.GetValue<double>() ?? 0;
                var frame = Guid.TryParse(Workspace.Str(shape["frameId"]), out var f) && f != id && objects.TryGetValue(f, out var fo) ? fo : null;
                var (ox, oy) = frame is null ? (0.0, 0.0) : (D(frame["x"]) + shifts.GetValueOrDefault(Guid.Parse(Workspace.Str(frame["id"])!)).X, D(frame["y"]) + shifts.GetValueOrDefault(Guid.Parse(Workspace.Str(frame["id"])!)).Y);
                var (cx, cy) = (D(shape["x"]) + shifts.GetValueOrDefault(id).X, D(shape["y"]) + shifts.GetValueOrDefault(id).Y);
                var r = new Rect(c.X is { } x ? ox + x : cx + (c.Dx ?? 0), c.Y is { } y ? oy + y : cy + (c.Dy ?? 0),
                    c.Width ?? D(shape["width"]), c.Height ?? D(shape["height"]));
                var asked = r;
                if (IsInstanceHead(shape) && (c.Width is not null || c.Height is not null))
                {
                    var resized = ComponentInstance.Resize(Within(objects, id).Select(kv => (kv.Key, kv.Value)).Prepend((id, shape)).ToList(), c.Width, c.Height);
                    r = r with { Width = resized.Width, Height = resized.Height };
                    stretched = resized.Rects;
                    floor = resized.Floor;
                }
                copy["width"] = r.Width;
                copy["height"] = r.Height;
                moved = (r.X - cx, r.Y - cy);
                sets.AddRange(Shapes.Placed(r));
                if (Workspace.Str(shape["type"]) == "path" && shape["content"] is JsonArray pathContent)
                    sets.Add(("content", Shapes.Remapped(pathContent, new Rect(D(shape["x"]), D(shape["y"]), D(shape["width"]), D(shape["height"])), r)));
                if (isText && !content) sets.Add(("position-data", null));
                if (c.Width is not null && ComponentInstance.AutoWidth(shape)) sets.Add(("grow-type", "fixed"));
                said.Add($"at {Workspace.Num(r.X - ox)},{Workspace.Num(r.Y - oy)}{FrameWords(frame, c)} size {Workspace.Num(r.Width)}×{Workspace.Num(r.Height)}{Draw.AskedWords(asked.Width, asked.Height, r.Width, r.Height, floor)}");
            }
            if (shape["shapeRef"] is not null)
            {
                var touched = new HashSet<string>((shape["touched"] as JsonArray ?? []).Select(t => t?.GetValue<string>() ?? ""));
                if (content) touched.Add("content-group");
                if (!isText && c.Fill is not null) touched.Add("fill-group");
                if (c.Hidden is not null) touched.Add("visibility-group");
                if (c.Places) touched.Add("geometry-group");
                if (c.Radius is not null) touched.Add("radius-group");
                if (c.Stroke is not null || c.StrokeWidth is not null || c.StrokeAlign is not null) touched.Add("stroke-group");
                if (c.Opacity is not null) touched.Add("layer-effects-group");
                sets.Add(("touched", new JsonArray(touched.Where(t => t.Length > 0).Select(t => (JsonNode)JsonValue.Create(t)!).ToArray())));
            }
            updates.Add(ComponentChanges.ModObj(id, pageId, sets.ToArray()));
            if (c.Order is { } order && Guid.TryParse(Workspace.Str(shape["parentId"]), out var parentId) && objects.TryGetValue(parentId, out var parentShape))
            {
                updates.Add(ComponentChanges.MovObjects(pageId, parentId, id, order == "front" ? (parentShape["shapes"] as JsonArray)?.Count ?? 0 : 0));
                said.Add(order == "front" ? "to the front" : "to the back");
            }
            if (moved != (0, 0)) shifts[id] = (shifts.GetValueOrDefault(id).X + moved.X, shifts.GetValueOrDefault(id).Y + moved.Y);
            if (moved != (0, 0) || stretched.Count > 0)
                foreach (var (inner, o) in Within(objects, id))
                {
                    var before = shifts.GetValueOrDefault(inner);
                    shifts[inner] = (before.X + moved.X, before.Y + moved.Y);
                    var follow = stretched.TryGetValue(inner, out var box)
                        ? Shapes.Placed(box with { X = box.X + moved.X, Y = box.Y + moved.Y }).Append(("touched", TouchedWith(o, "geometry-group"))).ToList()
                        : Shapes.Moved(o, shifts[inner].X, shifts[inner].Y).ToList();
                    if (Workspace.Str(o["type"]) == "text") follow.Add(("position-data", null));
                    if (stretched.ContainsKey(inner) && ComponentInstance.AutoWidth(o)) follow.Add(("grow-type", "fixed"));
                    updates.Add(ComponentChanges.ModObj(inner, pageId, follow.ToArray()));
                }
            lines.Add($"{(c.Shape is null ? "board " + In(c) : $"{Workspace.Q(c.Shape)}{Workspace.HiddenWords(objects, id)} in {In(c)}")}{(c.Shape is null ? Workspace.HiddenWords(objects, id) : "")}: {string.Join(", ", said)}");
            if (isText)
            {
                copy["name"] = c.Name ?? Workspace.Str(shape["name"]);
                if (TextFit.Warning(copy) is { } overflow) lines.Add(overflow);
            }
            if (Workspace.MainComponentOf(objects, id) is { } main && !mains.Contains(main)) mains.Add(main);
        }
        foreach (var main in mains) lines.Add($"{Workspace.Q(main)} {Workspace.LibraryUpdateNote}");
        await api.UpdateFileAsync(file, updates, ct);
        return $"changed {found.Count} shapes on {Workspace.Q(slot.Page.Name)}\n" + string.Join("\n", lines);
    }

    /// <summary>
    /// Restyles the content of a text in place: font, weight and size on every run, or the content rewritten
    /// as runs, built as draw_shapes builds them from the first run's style; alignment is kept.
    /// </summary>
    private static void Restyle(JsonObject text, ShapeChange c, Draw.TeamFonts? fonts)
    {
        var leaves = ComponentInstance.Leaves(text).ToList();
        var first = leaves.FirstOrDefault() ?? throw new InvalidOperationException("the text has no run to change");
        var root = (JsonObject)text["content"]!;
        static int Weight(JsonObject leaf) => int.TryParse(Workspace.Str(leaf["fontWeight"]), out var w) ? w : Draw.DefaultFontWeight;
        static int Size(JsonObject leaf) => int.TryParse(Workspace.Str(leaf["fontSize"]), out var n) ? n : Draw.DefaultFontSize;
        TeamFont? FontOf(JsonObject current, int? weight)
        {
            var family = c.FontFamily ?? (current["fontId"] is null ? null : Workspace.Str(current["fontFamily"]));
            var wanted = weight ?? c.FontWeight;
            if (family is null)
                return wanted is null ? null : throw new ArgumentException("font_weight needs a font: give font_family too, or omit font_weight.");
            return fonts!.Find(family, wanted ?? (current["fontId"] is null ? Draw.DefaultFontWeight : Weight(current)));
        }

        if (c.Runs is not null)
        {
            var (color, opacity) = c.Fill is not null ? Shapes.ParseColor(c.Fill)
                : (Workspace.Str(first["fills"]?[0]?["fillColor"]) ?? "#000000", first["fills"]?[0]?["fillOpacity"]?.GetValue<double>() ?? 1);
            var size = c.FontSize ?? Size(first);
            var runs = c.Runs.Select(r =>
            {
                var (rc, ro) = r.Fill is null ? (color, opacity) : Shapes.ParseColor(r.Fill);
                return new TextRun(r.Text, rc, ro, FontOf(first, r.FontWeight), r.FontSize ?? size);
            }).ToList();
            var align = c.TextAlign ?? Workspace.Str(root["children"]?[0]?["children"]?[0]?["textAlign"]);
            text["content"] = Shapes.TextContent(runs, align, c.VerticalAlign ?? Workspace.Str(root["verticalAlign"]));
            return;
        }
        foreach (var leaf in leaves)
        {
            var size = c.FontSize ?? Size(leaf);
            if (c.FontFamily is not null || c.FontWeight is not null) Shapes.StyleLeaf(leaf, FontOf(leaf, null), size);
            else if (c.FontSize is not null) leaf["fontSize"] = size.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (c.VerticalAlign is not null) root["verticalAlign"] = c.VerticalAlign;
        if (c.TextAlign is not null)
            foreach (var paragraph in Paragraphs(root)) paragraph["textAlign"] = c.TextAlign;
        text.Remove("positionData");
    }

    private async Task<Library?> ChangeInstanceAsync(ShapeChange c, Guid id, JsonObject shape, IReadOnlyDictionary<Guid, JsonObject> objects,
        PenpotFile file, Guid pageId, Library? library, List<JsonObject> updates, List<string> lines, Dictionary<Guid, (double X, double Y)> shifts, CancellationToken ct)
    {
        static double D(JsonNode? n) => n?.GetValue<double>() ?? 0;
        var name = Workspace.Str(shape["name"]) ?? "";
        var glyph = c.Glyph is null ? null : Draw.GlyphOf(c.Glyph);
        var inner = Within(objects, id).Select(kv => (Id: kv.Key, Shape: kv.Value)).Prepend((Id: id, Shape: shape)).ToList();
        var said = new List<string>();
        var who = $"{Workspace.Q(name)} in {In(c)}";
        if (c.Variant is null)
        {
            var clones = inner.Select(k => new JsonObject { ["obj"] = k.Shape.DeepClone() }).ToList();
            var shown = ComponentInstance.Override(clones, name, c.Text, glyph, c.Texts);
            for (var i = 0; i < inner.Count; i++)
            {
                var clone = (JsonObject)clones[i]["obj"]!;
                var edits = new List<(string, JsonNode?)>();
                var groups = (JsonObject)inner[i].Shape.DeepClone();
                if (clone["content"]?.ToJsonString() != inner[i].Shape["content"]?.ToJsonString())
                {
                    edits.AddRange([("content", clone["content"]!.DeepClone()), ("position-data", null)]);
                    groups["touched"] = TouchedWith(groups, "content-group");
                    if (ComponentInstance.AutoWidth(inner[i].Shape) && (inner[i].Shape["touched"] as JsonArray ?? []).Any(t => t?.GetValue<string>() == "geometry-group"))
                        edits.Add(("grow-type", "fixed"));
                }
                if (Workspace.IsHidden(clone) != Workspace.IsHidden(inner[i].Shape))
                {
                    edits.Add(("hidden", Workspace.IsHidden(clone) ? true : null));
                    groups["touched"] = TouchedWith(groups, "visibility-group");
                }
                if (edits.Count == 0) continue;
                edits.Add(("touched", groups["touched"]!.DeepClone()));
                updates.Add(ComponentChanges.ModObj(inner[i].Id, pageId, edits.ToArray()));
            }
            lines.Add($"{who}: {shown}");
            foreach (var changed in ComponentInstance.ChangedTexts(clones.Select(k => (JsonObject)k["obj"]!).Where((k, i) => k["content"]?.ToJsonString() != inner[i].Shape["content"]?.ToJsonString())))
                if (TextFit.Warning(changed) is { } fit) lines.Add(fit);
            return library;
        }

        library ??= await Library.LoadAsync(api, file, ct);
        var switched = library.Switch(Guid.Parse(Workspace.Str(shape["componentFile"])!), Guid.Parse(Workspace.Str(shape["componentId"])!), c.Variant);
        var parentId = Guid.Parse(Workspace.Str(shape["parentId"])!);
        var index = (objects[parentId]["shapes"] as JsonArray ?? []).Select(k => Workspace.Str(k)).ToList().IndexOf(id.ToString());
        var frame = Guid.TryParse(Workspace.Str(shape["frameId"]), out var frameId) && frameId != id && objects.TryGetValue(frameId, out var frameShape) ? frameShape : null;
        var frameShift = frame is null ? default : shifts.GetValueOrDefault(Guid.Parse(Workspace.Str(frame["id"])!));
        var ownShift = shifts.GetValueOrDefault(id);
        var (frameX, frameY) = frame is null ? (0.0, 0.0) : (D(frame["x"]) + frameShift.X, D(frame["y"]) + frameShift.Y);
        var place = new Rect(c.X is { } px ? frameX + px : D(shape["x"]) + ownShift.X + (c.Dx ?? 0), c.Y is { } py ? frameY + py : D(shape["y"]) + ownShift.Y + (c.Dy ?? 0),
            c.Width ?? D(shape["width"]), c.Height ?? D(shape["height"]));
        var added = ComponentInstance.Instantiate(pageId, parentId, Guid.Parse(Workspace.Str(shape["frameId"])!), place.X, place.Y,
            switched.LibraryId, switched.Id, switched.Objects, switched.MainInstanceId);
        added[0]["obj"]!["name"] = name;
        added[0]["index"] = index;
        var nested = shape["componentRoot"] is not JsonValue rootFlag || !rootFlag.TryGetValue<bool>(out var isRoot) || !isRoot;
        if (nested)
        {
            var head = (JsonObject)added[0]["obj"]!;
            head.Remove("componentRoot");
            var slot = (shape["touched"] as JsonArray ?? []).Select(t => t?.GetValue<string>() ?? "").FirstOrDefault(t => t.StartsWith("swap-slot-", StringComparison.Ordinal))
                       ?? (Workspace.Str(shape["shapeRef"]) is { } reference ? "swap-slot-" + reference : null);
            if (slot is not null) head["touched"] = new JsonArray(slot);
        }
        var newTexts = ComponentInstance.Keyed(added.Select(a => (JsonObject)a["obj"]!).ToList()).Where(k => Workspace.Str(k.Shape["type"]) == "text").Select(k => k.Key).ToHashSet();
        var slots = new Dictionary<string, string>();
        foreach (var (oldShape, key) in ComponentInstance.Keyed(inner.Select(k => k.Shape).ToList()).Where(k => Workspace.Str(k.Shape["type"]) == "text"
                                              && (k.Shape["touched"] as JsonArray ?? []).Any(t => t?.GetValue<string>() == "content-group")))
        {
            if (newTexts.Contains(key)) slots.TryAdd(key, string.Concat(ComponentInstance.Leaves(oldShape).Select(l => Workspace.Str(l["text"]) ?? "")));
        }
        foreach (var (slot, value) in c.Texts ?? new Dictionary<string, string>()) slots[slot] = value;
        string? Carried(Func<JsonObject, bool> role, Func<JsonObject, bool> inNew) =>
            inner.Where(k => role(k.Shape) && (k.Shape["touched"] as JsonArray ?? []).Any(t => t?.GetValue<string>() == "content-group")).Select(k => k.Shape).FirstOrDefault() is { } old
            && added.Any(a => inNew((JsonObject)a["obj"]!))
                ? string.Concat(ComponentInstance.Leaves(old).Select(l => Workspace.Str(l["text"]) ?? ""))
                : null;
        var kept = ComponentInstance.Override(added, name, c.Text ?? Carried(ComponentInstance.IsLabel, ComponentInstance.IsLabel), glyph ?? Carried(ComponentInstance.IsGlyphText, ComponentInstance.IsGlyphText), slots);
        var boxes = added.Select(a => (Guid.Parse(a["id"]!.GetValue<string>()), (JsonObject)a["obj"]!)).ToList();
        var resizedBoxes = ComponentInstance.Resize(boxes, place.Width, place.Height);
        ComponentInstance.Apply(boxes, resizedBoxes);
        var placed = boxes[0].Item2;
        var placedWords = c.Places ? $", at {Workspace.Num(D(placed["x"]) - frameX)},{Workspace.Num(D(placed["y"]) - frameY)}{FrameWords(frame, c)} size {Workspace.Num(D(placed["width"]))}×{Workspace.Num(D(placed["height"]))}{Draw.AskedWords(place.Width, place.Height, D(placed["width"]), D(placed["height"]), resizedBoxes.Floor)}" : "";
        var hidden = Workspace.ReplacedName(name);
        updates.Add(nested
            ? ComponentChanges.ModObj(id, pageId, ("hidden", true), ("name", hidden), ("component-id", null), ("component-file", null), ("shape-ref", null))
            : ComponentChanges.ModObj(id, pageId, ("hidden", true), ("name", hidden)));
        if (nested)
            foreach (var (innerId, _) in inner.Skip(1)) updates.Add(ComponentChanges.ModObj(innerId, pageId, ("shape-ref", null)));
        updates.AddRange(added);
        foreach (var changed in ComponentInstance.ChangedTexts(boxes.Select(b => b.Item2)))
            if (TextFit.Warning(changed) is { } fit) lines.Add(fit);
        lines.Add($"{who}: variant {switched.Variant}{(kept.Length > 0 ? ", " + kept : "")}{placedWords}; the former {(nested ? "nested " : "")}instance is hidden and renamed {Workspace.Q(hidden)}");
        return library;
    }

    private static IEnumerable<JsonObject> Paragraphs(JsonObject root) =>
        (root["children"] as JsonArray ?? []).OfType<JsonObject>().SelectMany(set => (set["children"] as JsonArray ?? []).OfType<JsonObject>());

    private static string FrameWords(JsonObject? frame, ShapeChange c) =>
        frame is not null && Workspace.Str(frame["id"]) != Shapes.Root.ToString() && Workspace.Str(frame["name"]) is { } name
        && (string.IsNullOrWhiteSpace(c.Board) || !Workspace.PathEnds(c.Board, name))
            ? $" in {Workspace.Q(name)}" : "";

    private static string In(ShapeChange c) => string.IsNullOrWhiteSpace(c.Board) ? "the page" : Workspace.Q(c.Board);

    private static JsonNode TouchedWith(JsonObject shape, string group)
    {
        var touched = new HashSet<string>((shape["touched"] as JsonArray ?? []).Select(t => t?.GetValue<string>() ?? "")) { group };
        return new JsonArray(touched.Where(t => t.Length > 0).Select(t => (JsonNode)JsonValue.Create(t)!).ToArray());
    }

    private static bool IsInstanceHead(JsonObject shape) =>
        IsInstanceRoot(shape)
        || (shape["componentId"] is not null && shape["shapeRef"] is not null
            && !(shape["mainInstance"] is JsonValue m && m.TryGetValue<bool>(out var main) && main));

    private static bool IsInstanceRoot(JsonObject shape) =>
        shape["componentRoot"] is JsonValue r && r.TryGetValue<bool>(out var root) && root
        && !(shape["mainInstance"] is JsonValue m && m.TryGetValue<bool>(out var main) && main);

    private static IEnumerable<JsonObject> Above(IReadOnlyDictionary<Guid, JsonObject> objects, Guid id, Guid root)
    {
        var seen = new HashSet<Guid> { id };
        while (objects.TryGetValue(id, out var shape) && Guid.TryParse(Workspace.Str(shape["parentId"]), out id) && id != root && seen.Add(id)
               && objects.TryGetValue(id, out var parent))
            yield return parent;
    }

    private static string PathIn(IReadOnlyDictionary<Guid, JsonObject> objects, Guid id, Guid root)
    {
        var names = new List<string>();
        var seen = new HashSet<Guid>();
        while (id != root && seen.Add(id) && objects.TryGetValue(id, out var shape))
        {
            names.Add(Workspace.Str(shape["name"]) ?? "");
            if (!Guid.TryParse(Workspace.Str(shape["parentId"]), out id)) break;
        }
        names.Reverse();
        return string.Join("/", names);
    }

    internal static IEnumerable<KeyValuePair<Guid, JsonObject>> Within(IReadOnlyDictionary<Guid, JsonObject> objects, Guid root)
    {
        var queue = new Queue<Guid>();
        if (objects[root]["shapes"] is JsonArray top)
            foreach (var k in top) if (Guid.TryParse(Workspace.Str(k), out var id)) queue.Enqueue(id);
        var seen = new HashSet<Guid>();
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!seen.Add(id) || !objects.TryGetValue(id, out var o)) continue;
            yield return new(id, o);
            if (o["shapes"] is JsonArray kids)
                foreach (var k in kids) if (Guid.TryParse(Workspace.Str(k), out var kid)) queue.Enqueue(kid);
        }
    }
}
