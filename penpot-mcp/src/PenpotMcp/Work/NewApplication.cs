using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed class NewApplication(PenpotApi api)
{
    public const string CoverBoard = "Couverture";
    private readonly Workspace _ws = new(api);

    public async Task<string> RunAsync(string name, string project, string designSystem, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Parameter « name » is required: give the application's name and call again.");
        var all = await _ws.ApplicationsAsync(ct);
        var projects = await api.GetAllProjectsAsync(ct);
        var target = projects.FirstOrDefault(p => string.Equals(p.Name, project, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(
                $"No project is named {Workspace.Q(project)}. Projects: {Workspace.Names(projects.Select(p => p.Name))}. " +
                "Ask the person which one holds the application, or to create it in Penpot.");
        if (all.Any(a => a.Project.Id == target.Id && string.Equals(a.File.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(
                $"The project {Workspace.Q(target.Name)} already holds a file named {Workspace.Q(name)}: use it, or ask the person for another name.");
        var library = all.FirstOrDefault(a => string.Equals(a.File.Name, designSystem, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(
                $"No file is named {Workspace.Q(designSystem)}. Files: {Workspace.Names(all.Select(a => a.File.Name).Distinct())}. " +
                "Ask the person which file is the design system.");
        if (!library.File.IsShared)
            throw new InvalidOperationException(
                $"{Workspace.Q(library.File.Name)} is not shared as a library: ask the person to share it in Penpot, then call again.");

        var created = await api.CreateFileAsync(target.Id, name, ct);
        var file = await api.GetFileAsync(created.Id, ct);
        var cover = file.Pages[0];

        var titles = new[]
        {
            PageNames.Separator, PageNames.References,
            PageNames.Separator, PageNames.WorkInProgress,
            PageNames.Separator, PageNames.Archives,
        };
        var changes = new List<JsonObject> { PageChanges.RenamePage(cover.Id, PageNames.Cover) };
        foreach (var title in titles) changes.Add(PageChanges.AddPage(Guid.NewGuid(), title));

        var board = Guid.NewGuid();
        changes.Add(Shapes.Board(board, cover.Id, Shapes.Root, CoverBoard, new Rect(0, 0, 1280, 720), "#FFFFFF"));
        changes.Add(Shapes.Text(Guid.NewGuid(), cover.Id, board, name, new Rect(80, 300, 1120, 120), name, 64));
        changes.Add(PageChanges.SetThumbnail(board, cover.Id, true));
        await api.UpdateFileAsync(file, changes, ct);

        await api.LinkFileToLibraryAsync(created.Id, library.File.Id, ct);

        return string.Join("\n",
            $"application {Workspace.Q(name)} · project {Workspace.Q(target.Name)}",
            "pages: " + Workspace.Names(new[] { PageNames.Cover }.Concat(titles)),
            $"cover: board {Workspace.Q(CoverBoard)}, used as the file thumbnail",
            $"library: {Workspace.Q(library.File.Name)}");
    }
}
