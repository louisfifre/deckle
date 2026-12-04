using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>
/// Copies a board and everything it holds under a new name and place, so that a variant of a screen
/// starts from the screen itself (same frame, same title bar) rather than from shapes drawn again by
/// eye. The copy gets new ids; instances stay instances of their component.
/// </summary>
public sealed class CopyBoard(PenpotApi api, ClientProfile profile)
{
    private readonly Workspace _ws = new(api);

    public async Task<string> RunAsync(string application, string page, string board, string name, double x, double y,
        string? fromPage, bool replace, CancellationToken ct, string? inside = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("name is empty: give the copy its name.");
        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var slot = Workspace.FindPage(app.File.Name, layout, page);
        if (slot.Section == Section.References && profile != ClientProfile.Manager)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} is a reference page: open an exploration for the task and copy there.");
        if (slot.Section != Section.WorkInProgress && slot.Section != Section.References)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} is in {Workspace.SectionWords(slot.Section)}: copy onto an exploration page in work in progress.");
        var source = fromPage is null ? slot : Workspace.FindPage(app.File.Name, layout, fromPage);

        var objects = file.Objects(source.Page.Id);
        var (rootId, rootName) = Find(file, objects, source.Page.Name, board);
        var targetObjects = file.Objects(slot.Page.Id);
        var parentId = Shapes.Root;
        var (ox, oy) = (0.0, 0.0);
        if (inside is not null)
        {
            parentId = Find(file, targetObjects, slot.Page.Name, inside).Id;
            (ox, oy) = (D(targetObjects[parentId]["x"]), D(targetObjects[parentId]["y"]));
        }
        var taken = (targetObjects[parentId]["shapes"] as JsonArray ?? []).Select(k => Guid.TryParse(Workspace.Str(k), out var kid) ? kid : Guid.Empty)
            .Where(kid => targetObjects.TryGetValue(kid, out var o) && Workspace.Str(o["type"]) == "frame" && !Workspace.IsHidden(o)
                          && PlainText.Same(Workspace.Str(o["name"]), name)).Select(kid => (Id: kid, Name: name)).ToList();
        if (taken.Count > 0 && !replace)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} already has a board named {Workspace.Q(name)}{(inside is null ? "" : $" in {Workspace.Q(inside)}")}: give the copy another name, or replace it.");

        var copied = new List<(Guid Id, JsonObject Shape)> { (rootId, objects[rootId]) };
        var leftOut = 0;
        copied.AddRange(VisibleWithin(objects, rootId, () => leftOut++));
        if (copied.Any(c => c.Shape["mainInstance"] is JsonValue m && m.TryGetValue<bool>(out var main) && main))
            throw new InvalidOperationException(
                $"{Workspace.Q(board)} holds the main of a component: copy a board of the application, or place the component with draw_shapes.");

        var ids = copied.ToDictionary(c => c.Id, _ => Guid.NewGuid());
        if (ids.ContainsKey(parentId))
            throw new InvalidOperationException($"{Workspace.Q(inside!)} is inside {Workspace.Q(board)}: choose another board to copy into.");
        double dx = ox + x - D(objects[rootId]["x"]), dy = oy + y - D(objects[rootId]["y"]);
        Guid Map(JsonNode? node) => Guid.TryParse(Workspace.Str(node), out var old) && ids.TryGetValue(old, out var fresh) ? fresh : Shapes.Root;

        var changes = new List<JsonObject>();
        var said = "";
        foreach (var (oldId, _) in taken)
        {
            var hiddenName = Workspace.ReplacedName(name);
            changes.Add(ComponentChanges.ModObj(oldId, slot.Page.Id, ("hidden", true), ("name", hiddenName)));
            said = $"; the former {Workspace.Q(name)} is hidden and renamed {Workspace.Q(hiddenName)}";
        }
        foreach (var (oldId, shape) in copied)
        {
            var obj = (JsonObject)shape.DeepClone();
            obj.Remove("useForThumbnail");
            obj.Remove("positionData");
            obj["id"] = ids[oldId].ToString();
            var parent = oldId == rootId ? parentId : Map(shape["parentId"]);
            var frame = oldId == rootId ? parentId : Map(shape["frameId"]);
            obj["parentId"] = parent.ToString();
            obj["frameId"] = frame.ToString();
            if (shape["shapes"] is JsonArray kids)
                obj["shapes"] = new JsonArray(kids.Where(k => Guid.TryParse(Workspace.Str(k), out var kid) && ids.ContainsKey(kid)).Select(k => (JsonNode)JsonValue.Create(Map(k).ToString())!).ToArray());
            foreach (var (attr, val) in Shapes.Moved(shape, dx, dy)) obj[attr] = val;
            if (oldId == rootId) obj["name"] = PlainText.Of(name);
            changes.Add(new JsonObject
            {
                ["type"] = "add-obj",
                ["id"] = ids[oldId].ToString(),
                ["pageId"] = slot.Page.Id.ToString(),
                ["frameId"] = frame.ToString(),
                ["parentId"] = parent.ToString(),
                ["obj"] = obj,
            });
        }
        await api.UpdateFileAsync(file, changes, ct);
        return $"copied {Workspace.Q(rootName)} as {Workspace.Q(name)} at {Workspace.Num(x)},{Workspace.Num(y)}{(inside is null ? "" : $" in {Workspace.Q(inside)}")} on {Workspace.Q(slot.Page.Name)}, " +
               $"{copied.Count} shapes{(leftOut == 0 ? "" : $", {leftOut} hidden left out")}{said}; change it with change_shapes or draw_shapes with replace.";
    }

    private static IEnumerable<(Guid Id, JsonObject Shape)> VisibleWithin(IReadOnlyDictionary<Guid, JsonObject> objects, Guid root, Action leftOut)
    {
        var queue = new Queue<Guid>();
        void Enqueue(JsonObject parent)
        {
            if (parent["shapes"] is JsonArray kids)
                foreach (var k in kids) if (Guid.TryParse(Workspace.Str(k), out var id)) queue.Enqueue(id);
        }
        Enqueue(objects[root]);
        var seen = new HashSet<Guid>();
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!seen.Add(id) || !objects.TryGetValue(id, out var shape)) continue;
            if (Workspace.IsHidden(shape))
            {
                leftOut();
                continue;
            }
            yield return (id, shape);
            Enqueue(shape);
        }
    }

    private static double D(JsonNode? n) => n?.GetValue<double>() ?? 0;

    private static (Guid Id, string Name) Find(PenpotFile file, IReadOnlyDictionary<Guid, JsonObject> objects, string pageName, string board)
    {
        var all = Workspace.VisibleBoards(objects);
        var match = Workspace.MatchBoards(file, objects, all, b => b.Id, b => b.Name, b => b.Path, board);
        if (match.Count != 1)
            throw new InvalidOperationException(
                $"{(match.Count == 0 ? "no board" : "several boards")} named {Workspace.Q(board)} on {Workspace.Q(pageName)}" +
                (match.Count > 1 ? $": {Workspace.Names(match.Select(b => b.Path))}; write Parent/Child to choose" : "") +
                $". Boards: {Workspace.Names(all.Select(b => b.Path))}.");
        return (match[0].Id, Workspace.Str(objects[match[0].Id]["name"]) ?? "");
    }
}
