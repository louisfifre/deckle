namespace Deckle.Projects.Views;

public sealed partial class ProjectsWindow
{
    private ProjectPage? ProjectPageShown => _page as ProjectPage;

    public async Task ShowProjectForReviewAsync(string name, bool beginRename = false)
    {
        string id = _workspace.Store.Projects.FirstOrDefault(p => p.DisplayName == name)?.Id
            ?? throw new InvalidOperationException("No project has the name the self-check asked for.");

        ShowForReview(new ProjectsTarget.Project(id, beginRename));
        if (ProjectPageShown is { } page) await page.SettledForReview;
    }

    public async Task BeginRenameForReviewAsync()
    {
        ProjectPageShown?.BeginRenameForReview();
        await Task.Delay(100);
    }

    public bool IsRenamingForReview => ProjectPageShown?.IsRenamingForReview ?? false;

    public bool OpenVersionsFlyoutForReview() => ProjectPageShown?.OpenVersionsForReview() ?? false;

    public void CloseVersionsFlyoutForReview() => ProjectPageShown?.CloseVersionsForReview();

    public bool VersionsFlyoutIsOpenForReview => ProjectPageShown?.VersionsFlyoutIsOpenForReview ?? false;

    public IReadOnlyList<string> ProjectOutlineForReview => ProjectPageShown?.OutlineForReview ?? [];
}
