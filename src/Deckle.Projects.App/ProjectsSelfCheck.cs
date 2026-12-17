using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using System.Diagnostics;
using Deckle.Contributions;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Core;
using Deckle.Projects;
using Deckle.Projects.Views;
using Deckle.Vision;

namespace Deckle.Projects.App;

internal static partial class ProjectsSelfCheck
{
    internal static async Task RunProjectsWalkAsync(ProjectsWalkContext context)
    {
        var gate = new SelfCheckWalkGate(context.TargetView);
        try { await WalkProjectsAsync(context.Host, context.Report, context.Run, context.OutputFolder, context.Step, gate); }
        catch (OperationCanceledException) when (gate.Done) { }
        if (context.TargetView is not null && !gate.Reached) context.Report.Views = gate.Offered;
    }

    private static readonly DateTimeOffset ProjectsReviewNow = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

    private const int ProjectsDrawnWidth = 1280;
    private const int ProjectsWideWidth = 1600;
    private const int ProjectsDrawnHeight = 900;

    private delegate Task ProjectsCapture(string state, Func<Task>? reach = null, bool keepsPopup = false);

    private static void ProjectsCheck(bool holds, string what)
    {
        if (!holds) throw new InvalidOperationException(what);
    }

    private static async Task WalkProjectsAsync(
        ContributionHost host, SelfCheckReport report, InterfaceCaptureRun run, string outputFolder, Action<string> step,
        SelfCheckWalkGate gate)
    {
        var clock = Stopwatch.StartNew();

        Composition.Projects.CreateWorkspace = () => new ProjectsWorkspace(
            AppPaths.GetModuleDirectory(ProjectsContribution.ModuleId),
            new ReviewClock(ProjectsReviewNow),
            new NoTerminalLauncher(),
            new NoProjectOpener(),
            watchRuns: false);
        ProjectsWorkspace workspace = Composition.Projects.Workspace;

        var window = (ProjectsWindow)host.Ensure("projects");
        OffscreenWindow.ShowInactive(window);
        bool loaded = await WaitUntilLoadedAsync(window);
        if (loaded) ResizeProjects(window, ProjectsDrawnWidth, ProjectsDrawnHeight);

        async Task Capture(string state, Func<Task>? reach = null, bool keepsPopup = false)
        {
            gate.ThrowIfDone();
            bool photographed = gate.Photographs(state);
            step($"projects/{state}");
            var stateClock = Stopwatch.StartNew();
            if (!loaded)
            {
                report.Surfaces.Add(new SelfCheckSurface("projects", state, null, false, clock.ElapsedMilliseconds, null, 0, 0, "window-capture"));
                return;
            }
            try
            {
                if (reach is not null) await reach();
                await Task.Delay(400);
            }
            catch (Exception ex)
            {
                report.Surfaces.Add(new SelfCheckSurface("projects", state, null, false, stateClock.ElapsedMilliseconds, null, 0, 0,
                    "window-capture", Error: $"{ExceptionTypeName.Of(ex)}: {ex.Message}"));
                report.Save(outputFolder);
                return;
            }
            if (!photographed)
            {
                if (keepsPopup) await CloseTransientPopupsAsync(window);
                return;
            }
            (int closed, int left) = keepsPopup ? (0, 0) : await CloseTransientPopupsAsync(window);
            report.Surfaces.Add(await CaptureWindowFrameAsync(
                run, window, "projects", state, null, true, stateClock.ElapsedMilliseconds, closed, left));
            report.Save(outputFolder);
            if (keepsPopup) await CloseTransientPopupsAsync(window);
        }

        ProjectsCapture capture = Capture;
        if (workspace.Store.Projects.Count == 0) await WalkProjectsHomeEmptyAsync(window, capture);

        ProjectsSample sample = ProjectsSampleWorld.Create(Path.Combine(AppPaths.UserDataRoot, "self-check-sample-projects"));
        if (workspace.Store.Projects.Count == 0) sample.Populate(workspace.Store);

        await WalkProjectsHomeAsync(window, capture);
        await WalkProjectsCategoryAsync(window, capture);
        await WalkProjectsProjectAsync(window, workspace, sample, capture);
    }

    private static void ResizeProjects(ProjectsWindow window, int widthDip, int heightDip)
    {
        double scale = window.Content.XamlRoot?.RasterizationScale ?? 1.0;
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(widthDip * scale), (int)(heightDip * scale)));
    }

    private sealed class ReviewClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class NoTerminalLauncher : ITerminalLauncher
    {
        public TerminalStart Launch(TerminalCommand command) =>
            TerminalStart.Failed(TerminalStart.Console, "self-check");
    }

    private sealed class NoProjectOpener : IProjectOpener
    {
        public bool OpenInExplorer(string projectPath) => false;

        public bool OpenInTerminal(string projectPath) => false;

        public bool OpenScriptMenu(string projectPath) => false;

        public bool OpenWebPage(Uri page) => false;
    }
}
