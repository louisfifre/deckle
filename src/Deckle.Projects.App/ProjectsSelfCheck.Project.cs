using Deckle.Projects;
using Deckle.Projects.Views;

namespace Deckle.Projects.App;

internal static partial class ProjectsSelfCheck
{
    private static async Task WalkProjectsProjectAsync(
        ProjectsWindow window, ProjectsWorkspace workspace, ProjectsSample sample, ProjectsCapture capture)
    {
        bool git = sample.GitAvailable;
        bool menu = workspace.Shell is not null;

        await capture("p1", async () =>
        {
            await window.ShowProjectForReviewAsync(SampleProjectNames.Deckle);
            IReadOnlyList<string> page = window.ProjectOutlineForReview;
            ProjectsCheck(window.CurrentKindForReview == "project", "The window is not on the project's page.");
            ProjectsCheck(window.BackButtonShownForReview, "The back button is missing on a project's page.");
            ProjectsCheck(page.Contains("name: " + SampleProjectNames.Deckle), "The page does not show the project's name.");
            ProjectsCheck(page.Any(l => l.StartsWith("agent: ")), "The page does not show what an agent reads.");
            if (git) ProjectsCheck(page.Contains("version: v0.131.0"), "The page does not show the highest tag as the version.");
            if (git) ProjectsCheck(page.Contains("uncommitted: 3 files"), "The page does not count the three uncommitted files.");
            if (menu) ProjectsCheck(page.Any(l => l.StartsWith("accent: Build & run")), "The main action is not the accent button.");
        });

        await capture("p2", async () =>
        {
            await window.ShowProjectForReviewAsync(SampleProjectNames.VoxelMods);
            IReadOnlyList<string> page = window.ProjectOutlineForReview;
            if (git)
            {
                ProjectsCheck(window.OpenVersionsFlyoutForReview(), "The page has no list of versions to open.");
                await Task.Delay(300);
                ProjectsCheck(window.VersionsFlyoutIsOpenForReview, "The list of versions did not open.");
                ProjectsCheck(ProjectsPopupsOpen(window) > 0, "The list of versions is not a popup over the page.");
            }
            ProjectsCheck(page.Any(l => l.StartsWith("no menu: ")), "The page does not say the project has no script menu.");
        }, keepsPopup: true);
        window.CloseVersionsFlyoutForReview();

        ProjectEntry deckle = workspace.Store.FindByPath(sample.PathOf(SampleProjectNames.Deckle))
            ?? throw new InvalidOperationException("The sample's project is not in the store.");
        await capture("p3", async () =>
        {
            DateTimeOffset now = workspace.Clock.GetUtcNow();
            workspace.Board.Begin(deckle.Id, new ActionRun(
                1, new ActionRef("build-run.1"), "Build & run", now - TimeSpan.FromMinutes(5), "Build & run (self-check)"));
            workspace.Board.End(deckle.Id, RunOutcome.Failed, 1, now - TimeSpan.FromMinutes(4));
            workspace.Board.Begin(deckle.Id, new ActionRun(
                2, new ActionRef("self-check.0", "Debug"), "Self-check", now - TimeSpan.FromSeconds(72), "Self-check (self-check)"));

            await window.ShowProjectForReviewAsync(SampleProjectNames.Deckle);
            IReadOnlyList<string> page = window.ProjectOutlineForReview;
            ProjectsCheck(page.Any(l => l.StartsWith("main line: ") && l.Contains("waits for Self-check to end")),
                "The line under the header does not say the main action waits for Self-check.");
            if (menu)
            {
                ProjectsCheck(page.Any(l => l.StartsWith("accent: Build & run") && l.EndsWith("(off)")),
                    "The main action's button is not off while another action runs.");
                ProjectsCheck(page.Any(l => l.Contains("Running") && l.Contains("1 min 12 s")),
                    "The running action's card does not show its time.");
            }
        });
        workspace.Board.Forget(deckle.Id);

        await capture("p4", async () =>
        {
            await window.ShowProjectForReviewAsync(SampleProjectNames.Deckle, beginRename: true);
            if (!window.IsRenamingForReview) await window.BeginRenameForReviewAsync();
            await Task.Delay(200);
            ProjectsCheck(window.IsRenamingForReview, "The project's name is not being edited.");
        });
    }
}
