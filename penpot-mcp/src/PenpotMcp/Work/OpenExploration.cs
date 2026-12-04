using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed class OpenExploration(PenpotApi api, bool drawThroughApi)
{
    private readonly Workspace _ws = new(api);

    public async Task<string> RunAsync(string application, string taskId, string taskTitle, string? referencePage, CancellationToken ct, IReadOnlyList<string>? boards = null)
    {
        if (string.IsNullOrWhiteSpace(taskId))
            throw new ArgumentException("Parameter « task_id » is required: give the Anytype id of the task and call again.");
        if (!taskId.StartsWith("bafy", StringComparison.Ordinal))
            throw new ArgumentException($"« {taskId} » is not an Anytype id (they start with « bafy »): give the id of the Anytype task, then call again.");
        if (string.IsNullOrWhiteSpace(taskTitle))
            throw new ArgumentException("Parameter « task_title » is required: give the exact title of the task and call again.");

        if (boards is not null && referencePage is null)
            throw new ArgumentException("Parameter « boards » needs reference_page: give the reference page to copy from, or omit boards.");

        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var head = $"page {Workspace.Q(PlainText.Of(taskTitle))} · work in progress · {Workspace.Q(app.File.Name)}";

        if (layout.PagesIn(Section.WorkInProgress).Any(p => PlainText.Same(p.Name, taskTitle)))
            return head + "\nalready open";

        PageInfo? reference = null;
        if (referencePage is not null)
        {
            if (!drawThroughApi)
                throw new InvalidOperationException(
                    "Copying a page through the API is switched off: copy it with Penpot's own MCP, with the file open in a browser tab, " +
                    "or call open_exploration without reference_page.");
            reference = Workspace.FindPage(app.File.Name, layout, referencePage, Section.References).Page;
        }

        var newId = Guid.NewGuid();
        var order = new PageOrder(file.Pages);
        var changes = new List<JsonObject> { PageChanges.AddPage(newId, taskTitle) };
        var copied = 0;
        if (reference is not null)
        {
            var only = new HashSet<Guid>();
            var visible = Workspace.TopBoards(file, reference.Id);
            foreach (var wanted in boards ?? [])
            {
                var hit = visible.Where(b => PlainText.Same(b.Name, wanted)).ToList();
                if (hit.Count == 0)
                    throw new InvalidOperationException(
                        $"{Workspace.Q(reference.Name)} has no board named {Workspace.Q(wanted)}. Boards: {Workspace.Names(visible.Select(b => b.Name))}.");
                only.UnionWith(hit.Select(b => b.Id));
            }
            var copy = PageCopy.CopyInto(newId, file.Objects(reference.Id), boards is null ? null : only);
            copied = copy.Count;
            changes.AddRange(copy);
        }
        var slot = layout.IndexForNewExploration;
        order.Add(newId, taskTitle);
        if (slot < file.Pages.Count) changes.Add(PageChanges.MovePage(newId, order.Move(newId, slot)));

        await api.UpdateFileAsync(file, changes, ct);

        return head + "\n" + (reference is null
            ? "empty page"
            : $"copied from {Workspace.Q(reference.Name)}: {copied} shapes" + (boards is null ? "" : $" ({Workspace.Names(boards)})"));
    }
}
