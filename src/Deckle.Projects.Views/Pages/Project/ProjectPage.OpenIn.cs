using Deckle.Diagnostics;
using Microsoft.UI.Xaml;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage
{
    private void ApplyOpenIn(ProjectEntry project)
    {
        List<OpenInLink> links = [];

        if (_context.Hooks.OpenInFolders is { } openInFolders)
        {
            links.Add(new OpenInLink("folders", ProjectsGlyphs.Library, ProjectsText.Get("Project_OpenInFolders"),
                () => _ = RunHookAsync(openInFolders, project.Path)));
        }

        links.Add(new OpenInLink("explorer", ProjectsGlyphs.FolderOpen, ProjectsText.Get("Project_OpenInExplorer"),
            () => _context.Workspace.Opener.OpenInExplorer(project.Path)));
        links.Add(new OpenInLink("terminal", ProjectsGlyphs.Keyboard, ProjectsText.Get("Project_OpenInTerminal"),
            () => _context.Workspace.Opener.OpenInTerminal(project.Path)));

        if (_context.Workspace.Readings.Get(project.Id)?.Remote is { } remote)
        {
            links.Add(new OpenInLink("remote", ProjectsGlyphs.Globe, remote.HostName,
                () => _context.Workspace.Opener.OpenWebPage(remote.WebPage),
                ProjectsText.Format("Project_OpenInHost_Format", remote.HostName)));
        }

        OpenIn.Apply(links);
    }

    private async Task RunHookAsync(Func<string, Task> hook, string path)
    {
        try
        {
            await hook(path);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DeckleProjectsSource.Log.ProjectsPageFailed("project", ExceptionTypeName.Of(ex));
        }
    }
}
