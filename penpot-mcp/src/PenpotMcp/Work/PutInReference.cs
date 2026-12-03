using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed class PutInReference(PenpotApi api)
{
    private readonly Workspace _ws = new(api);

    public async Task<string> RunAsync(string application, string explorationPage, string? referencePage, CancellationToken ct)
    {
        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var name = app.File.Name;
        var exploration = Workspace.FindPage(name, layout, explorationPage, Section.WorkInProgress).Page;
        PageInfo? old = referencePage is null
            ? null
            : Workspace.FindPage(name, layout, referencePage, Section.References).Page;

        var order = new PageOrder(file.Pages);
        var changes = new List<JsonObject>();
        var newId = Guid.NewGuid();
        var newName = old?.Name ?? exploration.Name;
        var oldNewName = old is null ? null : $"{old.Name} (avant « {exploration.Name} »)";

        if (old is not null)
        {
            changes.Add(PageChanges.RenamePage(old.Id, oldNewName!));
            order.Rename(old.Id, oldNewName!);
        }
        changes.Add(PageChanges.AddPage(newId, newName));
        order.Add(newId, newName);
        changes.AddRange(PageCopy.CopyInto(newId, file.Objects(exploration.Id)));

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
