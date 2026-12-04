using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed class PutInReference(PenpotApi api)
{
    private readonly Workspace _ws = new(api);

    public Task<string> RunAsync(string application, string explorationPage, string? referencePage, CancellationToken ct) =>
        RunAsync(application, explorationPage, referencePage, null, ct);

    /// <param name="referencePage">The reference page the exploration replaces; when no reference page has
    /// this name, the name of the new reference page; null names the new page after the exploration.</param>
    /// <param name="boards">The boards of the exploration that go into the reference; null for every visible one.</param>
    public async Task<string> RunAsync(string application, string explorationPage, string? referencePage,
        IReadOnlyList<string>? boards, CancellationToken ct)
    {
        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var name = app.File.Name;
        var exploration = Workspace.FindPage(name, layout, explorationPage, Section.WorkInProgress).Page;
        PageInfo? old = referencePage is not null && layout.PagesIn(Section.References).Any(p => PlainText.Same(p.Name, referencePage))
            ? Workspace.FindPage(name, layout, referencePage, Section.References).Page
            : null;

        var objects = file.Objects(exploration.Id);
        HashSet<Guid> only;
        if (boards is null)
            only = (objects.TryGetValue(Shapes.Root, out var root) && root["shapes"] is JsonArray top ? top : [])
                .Select(n => Guid.TryParse(Workspace.Str(n), out var id) ? id : Guid.Empty)
                .Where(id => objects.TryGetValue(id, out var shape) && !Workspace.IsHidden(shape)).ToHashSet();
        else
        {
            var visible = Workspace.TopBoards(file, exploration.Id);
            only = [];
            foreach (var wanted in boards)
            {
                var hit = visible.Where(b => PlainText.Same(b.Name, wanted)).ToList();
                if (hit.Count != 1)
                    throw new InvalidOperationException(
                        $"{Workspace.Q(exploration.Name)} has {(hit.Count == 0 ? "no board" : "several boards")} named {Workspace.Q(wanted)}. " +
                        $"Boards: {Workspace.Names(visible.Select(b => b.Name))}.");
                only.Add(hit[0].Id);
            }
        }

        var order = new PageOrder(file.Pages);
        var changes = new List<JsonObject>();
        var newId = Guid.NewGuid();
        var newName = old?.Name ?? referencePage ?? exploration.Name;
        var oldNewName = old is null ? null : $"{old.Name} (avant « {exploration.Name} »)";

        if (old is not null)
        {
            changes.Add(PageChanges.RenamePage(old.Id, oldNewName!));
            order.Rename(old.Id, oldNewName!);
        }
        changes.Add(PageChanges.AddPage(newId, newName));
        order.Add(newId, newName);
        changes.AddRange(PageCopy.CopyInto(newId, objects, only));

        var slot = old is null ? order.Layout.IndexEndOfReferences : order.IndexOf(old.Id);
        changes.Add(PageChanges.MovePage(newId, order.Move(newId, slot)));

        changes.Add(PageChanges.MovePage(exploration.Id, order.Move(exploration.Id, order.Layout.IndexTopOfArchives)));
        if (old is not null)
            changes.Add(PageChanges.MovePage(old.Id, order.Move(old.Id, order.IndexOf(exploration.Id) + 1)));

        await api.UpdateFileAsync(file, changes, ct);

        var lines = new List<string> { old is null ? $"reference {Workspace.Q(newName)} added" : $"reference {Workspace.Q(newName)} now holds {Workspace.Q(exploration.Name)}" };
        lines.Add(old is null
            ? $"archives: {Workspace.Q(exploration.Name)}"
            : $"archives: {Workspace.Q(exploration.Name)}, then {Workspace.Q(oldNewName!)}");
        return string.Join("\n", lines);
    }
}
