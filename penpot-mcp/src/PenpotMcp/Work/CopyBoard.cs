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
        string? fromPage, bool replace, CancellationToken ct)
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

        var boards = Workspace.TopBoards(file, source.Page.Id);
        var match = boards.Where(b => PlainText.Same(b.Name, board)).ToList();
        if (match.Count != 1)
            throw new InvalidOperationException(
                $"{(match.Count == 0 ? "no board" : "several boards")} named {Workspace.Q(board)} on {Workspace.Q(source.Page.Name)}. " +
                $"Boards: {Workspace.Names(boards.Select(b => b.Name))}.");
        var taken = Workspace.TopBoards(file, slot.Page.Id).Where(b => PlainText.Same(b.Name, name)).ToList();
        if (taken.Count > 0 && !replace)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} already has a board named {Workspace.Q(name)}: give the copy another name, or replace it.");

        var objects = file.Objects(source.Page.Id);
        var rootId = match[0].Id;
        var copied = new List<(Guid Id, JsonObject Shape)> { (rootId, objects[rootId]) };
        copied.AddRange(ChangeShapes.Within(objects, rootId).Select(kv => (kv.Key, kv.Value)));
        if (copied.Any(c => c.Shape["mainInstance"] is JsonValue m && m.TryGetValue<bool>(out var main) && main))
            throw new InvalidOperationException(
                $"{Workspace.Q(board)} holds the main of a component: copy a board of the application, or place the component with draw_shapes.");

        static double D(JsonNode? n) => n?.GetValue<double>() ?? 0;
        double dx = x - D(objects[rootId]["x"]), dy = y - D(objects[rootId]["y"]);
        var ids = copied.ToDictionary(c => c.Id, _ => Guid.NewGuid());
        Guid Map(JsonNode? node) => Guid.TryParse(Workspace.Str(node), out var old) && ids.TryGetValue(old, out var fresh) ? fresh : Shapes.Root;

        var changes = new List<JsonObject>();
        var said = "";
        foreach (var (oldId, _) in taken)
        {
            var hiddenName = $"{name} (remplacé {DateTime.Now.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)})";
            changes.Add(ComponentChanges.ModObj(oldId, slot.Page.Id, ("hidden", true), ("name", hiddenName)));
            said = $"; the former {Workspace.Q(name)} is hidden and renamed {Workspace.Q(hiddenName)}";
        }
        foreach (var (oldId, shape) in copied)
        {
            var obj = (JsonObject)shape.DeepClone();
            obj.Remove("useForThumbnail");
            obj.Remove("positionData");
            obj["id"] = ids[oldId].ToString();
            var parent = oldId == rootId ? Shapes.Root : Map(shape["parentId"]);
            var frame = oldId == rootId ? Shapes.Root : Map(shape["frameId"]);
            obj["parentId"] = parent.ToString();
            obj["frameId"] = frame.ToString();
            if (shape["shapes"] is JsonArray kids)
                obj["shapes"] = new JsonArray(kids.Select(k => (JsonNode)JsonValue.Create(Map(k).ToString())!).ToArray());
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
        return $"copied {Workspace.Q(match[0].Name)} as {Workspace.Q(name)} at {Workspace.Num(x)},{Workspace.Num(y)} on {Workspace.Q(slot.Page.Name)}, " +
               $"{copied.Count} shapes{said}; change it with change_shapes or draw_shapes with replace.";
    }
}
