using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed class MakeComponent(PenpotApi api)
{
    private readonly Workspace _ws = new(api);

    public async Task<string> RunAsync(string application, string page, string board, CancellationToken ct)
    {
        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        if (!app.File.IsShared)
            throw new InvalidOperationException(
                $"{Workspace.Q(app.File.Name)} is not shared as a library: components live in the design system. Ask the person which file is the design system.");

        var slot = Workspace.FindPage(app.File.Name, layout, page, Section.References);
        var pageId = slot.Page.Id;
        var objects = file.Objects(pageId);

        var found = objects
            .Where(kv => kv.Key != Shapes.Root && Workspace.Str(kv.Value["type"]) == "frame"
                         && string.Equals(Workspace.Str(kv.Value["name"]), board, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (found.Count == 0)
        {
            var names = objects.Where(kv => kv.Key != Shapes.Root && Workspace.Str(kv.Value["type"]) == "frame")
                .Select(kv => Workspace.Str(kv.Value["name"]) ?? "");
            throw new InvalidOperationException(
                $"No board named {Workspace.Q(board)} on {Workspace.Q(slot.Page.Name)}. Boards: {Workspace.Names(names)}. Give one of them.");
        }
        if (found.Count > 1)
            throw new InvalidOperationException(
                $"Several boards of {Workspace.Q(slot.Page.Name)} are named {Workspace.Q(board)}: ask the person which one is meant.");
        var (boardId, shape) = found[0];
        var boardName = Workspace.Str(shape["name"]) ?? "";

        var seen = new HashSet<Guid>();
        for (Guid? at = boardId; at is { } id && seen.Add(id) && objects.TryGetValue(id, out var s); at = ParentOf(s))
            if (s["componentId"] is not null)
                throw new InvalidOperationException(
                    $"{Workspace.Q(boardName)} is already a component, or sits inside one: make a component from another board, one that is not part of a component.");

        var (name, path) = ComponentChanges.Split(boardName);
        if (name.Length == 0)
            throw new InvalidOperationException($"{Workspace.Q(boardName)} has no name to give a component: rename the board, then call again.");
        var full = ComponentChanges.FullName(path, name);
        foreach (var (_, value) in file.Components)
        {
            if (value is not JsonObject c || c["deleted"] is JsonValue d && d.TryGetValue<bool>(out var gone) && gone) continue;
            if (string.Equals(ComponentChanges.FullName(Workspace.Str(c["path"]), Workspace.Str(c["name"])), full, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    $"{Workspace.Q(app.File.Name)} already has a component named {Workspace.Q(full)}: give the board another name.");
        }

        var changes = new List<JsonObject>();
        if (full != boardName) changes.Add(ComponentChanges.Rename(boardId, pageId, full));
        var componentId = Guid.NewGuid();
        changes.Add(ComponentChanges.AddComponent(componentId, name, path, boardId, pageId));
        changes.Add(ComponentChanges.MarkMainRoot(boardId, pageId, componentId, file.Id));
        var visited = new HashSet<Guid> { boardId };
        void Walk(JsonObject parent)
        {
            if (parent["shapes"] is not JsonArray kids) return;
            foreach (var kid in kids)
            {
                if (!Guid.TryParse(Workspace.Str(kid), out var kidId) || !objects.TryGetValue(kidId, out var child) || !visited.Add(kidId)) continue;
                changes.Add(ComponentChanges.MarkMainChild(kidId, pageId, child));
                Walk(child);
            }
        }
        Walk(shape);

        await api.UpdateFileAsync(file, changes, ct);
        return $"component {Workspace.Q(full)} made from board {Workspace.Q(boardName)} on {Workspace.Q(slot.Page.Name)}";

        Guid? ParentOf(JsonObject o) =>
            Guid.TryParse(Workspace.Str(o["parentId"]), out var p) && p != Shapes.Root ? p : null;
    }
}
