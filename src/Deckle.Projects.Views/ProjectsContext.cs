using Deckle.Diagnostics;
using Deckle.Shell;
using Microsoft.UI.Xaml;

namespace Deckle.Projects.Views;

internal sealed class ProjectsContext(IProjectsHost host, ProjectsWorkspace workspace, ProjectsHooks hooks)
{
    public ProjectsWorkspace Workspace { get; } = workspace;

    public ProjectStore Store => Workspace.Store;

    public ProjectsHooks Hooks { get; } = hooks;

    public XamlRoot? XamlRoot => host.XamlRoot;

    public bool WithoutCategoryOpen { get; set; }

    public void Navigate(ProjectsTarget target) => host.NavigateTo(target);

    public void GoBack() => host.GoBack();

    public void Dispatch(Action callback) =>
        host.Dispatcher.TryEnqueueOrLog(() => callback(), "PROJECTS", "page update");

    public async Task<ProjectEntry?> AddProjectAsync(string? categoryId = null)
    {
        string? path = await host.PickFolderAsync();
        if (string.IsNullOrEmpty(path)) return null;

        AddResult added = Workspace.AddProject(path, categoryId);
        if (added.AlreadyKnown)
        {
            Navigate(new ProjectsTarget.Project(added.Project.Id));
            return null;
        }

        if (added.Project.CategoryId is null) WithoutCategoryOpen = true;
        _ = Workspace.Readings.RefreshAsync([added.Project], CancellationToken.None);
        return added.Project;
    }

    public async Task RunMainActionAsync(string projectId)
    {
        try
        {
            await Workspace.StartMainActionAsync(projectId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DeckleProjectsSource.Log.ProjectsPageFailed("card", ExceptionTypeName.Of(ex));
        }
    }

    public Task RefreshReadingsAsync(IEnumerable<ProjectEntry> projects, CancellationToken cancellation) =>
        Workspace.Readings.RefreshAsync(projects, cancellation);
}
