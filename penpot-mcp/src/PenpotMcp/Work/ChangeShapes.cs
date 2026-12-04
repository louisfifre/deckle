using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>One change to a shape already drawn: its text, its color, or hiding it. Nothing is deleted.</summary>
public sealed record ShapeChange(string Board, string? Shape = null, string? Text = null, string? Fill = null, bool? Hidden = null);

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
            if (c.Text is null && c.Fill is null && c.Hidden is null)
                throw new ArgumentException($"The change of {Workspace.Q(c.Shape ?? c.Board)} changes nothing: give text, fill or hidden.");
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
            var inside = Within(objects, board[0].Id).Where(kv => PlainText.Same(Workspace.Str(kv.Value["name"]), c.Shape)).ToList();
            if (inside.Count != 1)
            {
                var names = Within(objects, board[0].Id).Select(kv => Workspace.Str(kv.Value["name"]) ?? "").Distinct();
                errors.Add($"{(inside.Count == 0 ? "no shape" : "several shapes")} named {Workspace.Q(c.Shape)} in {Workspace.Q(c.Board)}. Shapes: {Workspace.Names(names)}.");
                continue;
            }
            var (id, shape) = inside[0];
            if (c.Text is not null && Workspace.Str(shape["type"]) != "text")
                errors.Add($"{Workspace.Q(c.Shape)} in {Workspace.Q(c.Board)} is not a text: give text only to a text.");
            else found.Add((c, id, shape));
        }
        if (errors.Count > 0)
            throw new InvalidOperationException(errors.Count == 1
                ? $"Nothing was changed. {errors[0]}"
                : $"Nothing was changed; {errors.Count} changes need a fix:\n- " + string.Join("\n- ", errors));

        var updates = new List<JsonObject>();
        var lines = new List<string>();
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
            if (shape["shapeRef"] is not null)
            {
                var touched = new HashSet<string>((shape["touched"] as JsonArray ?? []).Select(t => t?.GetValue<string>() ?? ""));
                if (isText && (c.Text is not null || c.Fill is not null)) touched.Add("content-group");
                if (!isText && c.Fill is not null) touched.Add("fill-group");
                if (c.Hidden is not null) touched.Add("visibility-group");
                sets.Add(("touched", new JsonArray(touched.Where(t => t.Length > 0).Select(t => (JsonNode)JsonValue.Create(t)!).ToArray())));
            }
            updates.Add(ComponentChanges.ModObj(id, pageId, sets.ToArray()));
            lines.Add($"{Workspace.Q(c.Shape ?? c.Board)} in {Workspace.Q(c.Board)}: {string.Join(", ", said)}");
        }
        await api.UpdateFileAsync(file, updates, ct);
        return $"changed {found.Count} shapes on {Workspace.Q(slot.Page.Name)}\n" + string.Join("\n", lines);
    }

    private static IEnumerable<KeyValuePair<Guid, JsonObject>> Within(IReadOnlyDictionary<Guid, JsonObject> objects, Guid root)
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
