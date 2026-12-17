using Deckle.Diagnostics;

namespace Deckle.Projects;

public enum RemoveOutcome
{
    Removed,

    RefusedWhileRunning,

    NotFound,
}

public sealed class ProjectsWorkspace : IDisposable
{
    public ProjectsWorkspace(
        string moduleDirectory,
        TimeProvider? clock = null,
        ITerminalLauncher? launcher = null,
        IProjectOpener? opener = null,
        IProjectReader? reader = null,
        IScriptMenuReader? menuReader = null,
        string? shell = null,
        bool locateShell = true,
        bool watchRuns = true)
    {
        ModuleDirectory = moduleDirectory;
        Clock = clock ?? TimeProvider.System;
        Shell = shell ?? (locateShell ? ShellLocator.Find() : null);

        Store = new ProjectStore(moduleDirectory, Clock);
        Readings = new ProjectReadings(reader ?? new ProjectReader(clock: Clock));
        Menus = new ScriptMenuCache(menuReader ?? new ScriptMenuReader(Shell), Store);
        Board = new ActionRunBoard();

        Launcher = launcher ?? TerminalLaunchers.Create(TerminalChoiceFile.Read(moduleDirectory));
        Opener = opener ?? new ProjectOpener(Launcher, Shell);
        Runner = new ActionRunner(Board, Launcher, Path.Combine(moduleDirectory, "runs"), Shell, Clock, watch: watchRuns);

        Board.Changed += OnBoardChanged;
    }

    public string ModuleDirectory { get; }

    public TimeProvider Clock { get; }

    public string? Shell { get; }

    public ProjectStore Store { get; }

    public ProjectReadings Readings { get; }

    public ScriptMenuCache Menus { get; }

    public ActionRunBoard Board { get; }

    public ActionRunner Runner { get; }

    public ITerminalLauncher Launcher { get; }

    public IProjectOpener Opener { get; }

    public AddResult AddProject(string path, string? categoryId = null) => Store.AddProject(path, categoryId);

    public RemoveOutcome RemoveProject(string projectId)
    {
        if (Store.Find(projectId) is null) return RemoveOutcome.NotFound;
        if (Board.ActiveRun(projectId) is not null) return RemoveOutcome.RefusedWhileRunning;

        Store.RemoveProject(projectId);
        Readings.Forget(projectId);
        Board.Forget(projectId);
        Menus.Forget(projectId);
        return RemoveOutcome.Removed;
    }

    public Task<StartOutcome> StartMainActionAsync(string projectId)
    {
        ProjectEntry? project = Store.Find(projectId);
        PinnedAction? main = project?.MainAction;
        return project is null || main is null
            ? Task.FromResult(new StartOutcome(null, StartRefusal.NotPinned))
            : StartIfListed(project, main);
    }

    public Task<StartOutcome> StartPinnedActionAsync(string projectId, ActionRef action)
    {
        ProjectEntry? project = Store.Find(projectId);
        PinnedAction? pin = project?.Pinned.FirstOrDefault(p => p.Action == action);
        return project is null || pin is null
            ? Task.FromResult(new StartOutcome(null, StartRefusal.NotPinned))
            : StartIfListed(project, pin);
    }

    private Task<StartOutcome> StartIfListed(ProjectEntry project, PinnedAction pin)
    {
        IReadOnlyList<ScriptMenuEntry>? listed = Menus.Cached(project.Id);
        return listed is not null && !listed.Any(e => e.GivesPin(pin))
            ? Task.FromResult(new StartOutcome(null, StartRefusal.NotPinned))
            : Runner.StartAsync(project, pin);
    }

    public Task<AgentEstimate?> EstimateAgentTokensAsync(string projectId, CancellationToken cancellation)
    {
        ProjectEntry? project = Store.Find(projectId);
        return project is null
            ? Task.FromResult<AgentEstimate?>(null)
            : AgentReading.EstimateAsync(project.Path, cancellation);
    }

    private void OnBoardChanged(string projectId)
    {
        if (Board.ActiveRun(projectId) is not null) return;
        ProjectEntry? project = Store.Find(projectId);
        if (project is null) return;

        _ = RefreshAfterRunAsync(project);
    }

    private async Task RefreshAfterRunAsync(ProjectEntry project)
    {
        try
        {
            await Readings.RefreshAsync([project], CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            DeckleProjectsSource.Log.ReadingFailed(ExceptionTypeName.Of(ex));
        }
    }

    public void Dispose()
    {
        Board.Changed -= OnBoardChanged;
        Runner.Dispose();
        Readings.Dispose();
        Menus.Dispose();
    }
}
