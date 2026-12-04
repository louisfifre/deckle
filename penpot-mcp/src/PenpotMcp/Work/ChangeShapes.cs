using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>One change to a shape already drawn: its text, color, place, size, corners, border or opacity, or hiding it. Nothing is deleted.</summary>
public sealed record ShapeChange(string Board, string? Shape = null, string? Text = null, string? Fill = null, bool? Hidden = null,
    double? X = null, double? Y = null, double? Width = null, double? Height = null,
    double? Radius = null, string? Stroke = null, double? StrokeWidth = null, double? Opacity = null,
    double? Dx = null, double? Dy = null)
{
    public bool Places => X is not null || Y is not null || Width is not null || Height is not null || Dx is not null || Dy is not null;
    public bool Styles => Radius is not null || Stroke is not null || StrokeWidth is not null || Opacity is not null;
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
            if (c.Text is null && c.Fill is null && c.Hidden is null && !c.Places && !c.Styles)
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} changes nothing: give text, fill, hidden, x, y, width, height, radius, stroke, stroke_width or opacity.");
            if ((c.X is not null && c.Dx is not null) || (c.Y is not null && c.Dy is not null))
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} has x with dx or y with dy: give one of each pair.");
            if (c.Radius is < 0 || c.StrokeWidth is <= 0 || c.Opacity is < 0 or > 1)
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} needs radius at 0 or more, stroke_width above 0 and opacity from 0 to 1.");
            if (c.Stroke is not null && c.Stroke != "none") Shapes.ParseColor(c.Stroke);
            if (c.Width is <= 0 || c.Height is <= 0)
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} has a width or height that is not above 0.");
            if (c.Fill is not null) Shapes.ParseColor(c.Fill);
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
        foreach (var c in changes)
        {
            var board = boards.Where(b => PlainText.Same(b.Name, c.Board)).ToList();
            if (board.Count != 1)
            {
                errors.Add($"{(board.Count == 0 ? "no board" : "several boards")} named {Workspace.Q(c.Board)} on {Workspace.Q(slot.Page.Name)}. Boards: {Workspace.Names(boards.Select(b => b.Name))}.");
                continue;
            }
            if (c.Shape is null)
            {
                found.Add((c, board[0].Id, objects[board[0].Id]));
                continue;
            }
            // « Name * » stands for every shape whose name starts with « Name », as many as there are.
            var prefix = c.Shape.EndsWith('*') ? PlainText.Of(c.Shape[..^1]) : null;
            var inside = Within(objects, board[0].Id).Where(kv => prefix is null
                ? PlainText.Same(Workspace.Str(kv.Value["name"]), c.Shape)
                : PlainText.Of(Workspace.Str(kv.Value["name"]) ?? "").StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                  && (c.Hidden == false || !Workspace.IsHidden(kv.Value))).ToList();
            if (inside.Count == 0 || (prefix is null && inside.Count > 1))
            {
                var names = Within(objects, board[0].Id).Select(kv => Workspace.Str(kv.Value["name"]) ?? "").Distinct();
                errors.Add($"{(inside.Count == 0 ? "no shape" : "several shapes")} named {Workspace.Q(c.Shape)} in {Workspace.Q(c.Board)}. Shapes: {Workspace.Names(names)}.");
                continue;
            }
            foreach (var (id, shape) in inside) Check(c with { Shape = Workspace.Str(shape["name"]) }, id, shape);
        }

        void Check(ShapeChange c, Guid id, JsonObject shape)
        {
            var type = Workspace.Str(shape["type"]);
            if (c.Text is not null && type != "text")
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {Workspace.Q(c.Board)} is not a text: give text only to a text.");
            else if (c.Radius is not null && type is not ("rect" or "frame"))
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {Workspace.Q(c.Board)} is {type}: give radius only to a rectangle or a board.");
            else if (c.StrokeWidth is not null && c.Stroke is null && (shape["strokes"] as JsonArray ?? []).Count == 0)
                errors.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {Workspace.Q(c.Board)} has no border: give stroke with stroke_width.");
            else found.Add((c, id, shape));
        }
        if (errors.Count > 0)
            throw new InvalidOperationException(errors.Count == 1
                ? $"Nothing was changed. {errors[0]}"
                : $"Nothing was changed; {errors.Count} changes need a fix:\n- " + string.Join("\n- ", errors));

        var updates = new List<JsonObject>();
        var lines = new List<string>();
        var mains = new List<string>();
        foreach (var (c, id, shape) in found)
        {
            var copy = (JsonObject)shape.DeepClone();
            var sets = new List<(string, JsonNode?)>();
            var said = new List<string>();
            var isText = Workspace.Str(copy["type"]) == "text";
            if (c.Text is not null) { ComponentInstance.SetText(copy, c.Text); said.Add($"text « {c.Text} »"); }
            if (c.Fill is not null)
            {
                var (color, opacity) = Shapes.ParseColor(c.Fill);
                var fills = new JsonArray(new JsonObject { ["fillColor"] = color, ["fillOpacity"] = opacity });
                if (isText) ComponentInstance.SetTextFills(copy, fills);
                else sets.Add(("fills", fills));
                said.Add($"fill {c.Fill}");
            }
            if (isText && (c.Text is not null || c.Fill is not null))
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
            if (c.Stroke is not null || c.StrokeWidth is not null)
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
                        return (JsonNode)copy;
                    }).ToArray());
                else
                {
                    var (color, opacity) = Shapes.ParseColor(c.Stroke);
                    strokes = new JsonArray(new JsonObject
                    {
                        ["strokeColor"] = color, ["strokeOpacity"] = opacity, ["strokeWidth"] = width,
                        ["strokeStyle"] = "solid", ["strokeAlignment"] = "inner",
                    });
                }
                sets.Add(("strokes", strokes));
                said.Add(c.Stroke == "none" ? "no border" : $"border {c.Stroke ?? "kept"} {Workspace.Num(width)} px");
            }
            if (c.Opacity is { } layerOpacity) { sets.Add(("opacity", layerOpacity)); said.Add($"opacity {Workspace.Num(layerOpacity)}"); }
            var moved = (X: 0.0, Y: 0.0);
            if (c.Places)
            {
                static double D(JsonNode? n) => n?.GetValue<double>() ?? 0;
                var frame = Guid.TryParse(Workspace.Str(shape["frameId"]), out var f) && f != id && objects.TryGetValue(f, out var fo) ? fo : null;
                var (ox, oy) = frame is null ? (0.0, 0.0) : (D(frame["x"]), D(frame["y"]));
                var r = new Rect(c.X is { } x ? ox + x : D(shape["x"]) + (c.Dx ?? 0), c.Y is { } y ? oy + y : D(shape["y"]) + (c.Dy ?? 0),
                    c.Width ?? D(shape["width"]), c.Height ?? D(shape["height"]));
                moved = (r.X - D(shape["x"]), r.Y - D(shape["y"]));
                sets.AddRange(Shapes.Placed(r));
                if (isText && !(c.Text is not null || c.Fill is not null)) sets.Add(("position-data", null));
                said.Add($"at {Workspace.Num(r.X - ox)},{Workspace.Num(r.Y - oy)} size {Workspace.Num(r.Width)}×{Workspace.Num(r.Height)}");
            }
            if (shape["shapeRef"] is not null)
            {
                var touched = new HashSet<string>((shape["touched"] as JsonArray ?? []).Select(t => t?.GetValue<string>() ?? ""));
                if (isText && (c.Text is not null || c.Fill is not null)) touched.Add("content-group");
                if (!isText && c.Fill is not null) touched.Add("fill-group");
                if (c.Hidden is not null) touched.Add("visibility-group");
                if (c.Places) touched.Add("geometry-group");
                if (c.Radius is not null) touched.Add("radius-group");
                if (c.Stroke is not null || c.StrokeWidth is not null) touched.Add("stroke-group");
                if (c.Opacity is not null) touched.Add("layer-effects-group");
                sets.Add(("touched", new JsonArray(touched.Where(t => t.Length > 0).Select(t => (JsonNode)JsonValue.Create(t)!).ToArray())));
            }
            updates.Add(ComponentChanges.ModObj(id, pageId, sets.ToArray()));
            if (moved != (0, 0))
                foreach (var (inner, o) in Within(objects, id))
                {
                    var follow = Shapes.Moved(o, moved.X, moved.Y).ToList();
                    if (Workspace.Str(o["type"]) == "text") follow.Add(("position-data", null));
                    updates.Add(ComponentChanges.ModObj(inner, pageId, follow.ToArray()));
                }
            lines.Add($"{(c.Shape is null ? "board " + Workspace.Q(c.Board) : $"{Workspace.Q(c.Shape)} in {Workspace.Q(c.Board)}")}: {string.Join(", ", said)}");
            if (Workspace.MainComponentOf(objects, id) is { } main && !mains.Contains(main)) mains.Add(main);
        }
        foreach (var main in mains) lines.Add($"{Workspace.Q(main)} {Workspace.LibraryUpdateNote}");
        await api.UpdateFileAsync(file, updates, ct);
        return $"changed {found.Count} shapes on {Workspace.Q(slot.Page.Name)}\n" + string.Join("\n", lines);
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
