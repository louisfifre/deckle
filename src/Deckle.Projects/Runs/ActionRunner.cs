using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Projects;

public enum StartRefusal
{
    FolderMissing,
    NoMenu,
    NoShell,
    AlreadyRunning,

    NotPinned,

    TerminalUnavailable,
}

public sealed record StartOutcome(ActionRun? Run, StartRefusal? Refusal)
{
    public bool Started => Run is not null;
}

public interface IProcessProbe
{
    bool IsAlive(int processId);
}

public sealed class SystemProcessProbe(string? shell) : IProcessProbe
{
    private readonly string? _name = shell is null ? null : Path.GetFileNameWithoutExtension(shell);

    public bool IsAlive(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            if (process.HasExited) return false;
            return _name is null || string.Equals(process.ProcessName, _name, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}

// wt.exe returns at once whatever its command does, so a run cannot be awaited through it.
public sealed class ActionRunner : IDisposable
{
    public static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(20);

    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan StaleAfter = TimeSpan.FromDays(1);

    private static long _runCounter;

    private sealed class Watch(string projectId, ActionRun run, string folder)
    {
        public string ProjectId { get; } = projectId;
        public ActionRun Run { get; } = run;
        public string Folder { get; } = folder;
        public int? ProcessId { get; set; }
    }

    private readonly ActionRunBoard _board;
    private readonly ITerminalLauncher _launcher;
    private readonly string _runsFolder;
    private readonly string? _shell;
    private readonly TimeProvider _clock;
    private readonly TerminalWindowFinder _finder;
    private readonly IProcessProbe _probe;
    private readonly bool _watch;
    private readonly CancellationTokenSource _stop = new();
    private readonly object _gate = new();
    private readonly Dictionary<string, Watch> _watches = [];

    public ActionRunner(
        ActionRunBoard board, ITerminalLauncher launcher, string runsFolder, string? shell,
        TimeProvider? clock = null, TerminalWindowFinder? finder = null, IProcessProbe? probe = null, bool watch = true)
    {
        _board = board;
        _launcher = launcher;
        _runsFolder = runsFolder;
        _shell = shell;
        _clock = clock ?? TimeProvider.System;
        _finder = finder ?? new TerminalWindowFinder();
        _probe = probe ?? new SystemProcessProbe(shell);
        _watch = watch;
        DeleteStaleRuns();
    }

    public async Task<StartOutcome> StartAsync(ProjectEntry project, PinnedAction action)
    {
        if (!Directory.Exists(project.Path)) return Refused(StartRefusal.FolderMissing, "folder-missing");

        string menu = Path.Combine(project.Path, "scripts", "menu.ps1");
        if (!File.Exists(menu)) return Refused(StartRefusal.NoMenu, "no-menu");
        if (_shell is null) return Refused(StartRefusal.NoShell, "no-shell");

        long runId = Interlocked.Increment(ref _runCounter);
        string nonce = Random.Shared.Next(0x10000).ToString("x4");
        string title = $"{action.Label} · {project.DisplayName} ({nonce})";
        string folder = Path.Combine(_runsFolder, $"{runId}-{nonce}");
        var run = new ActionRun(runId, action.Action, action.Label, _clock.GetUtcNow(), title);

        if (_board.Begin(project.Id, run) is null) return Refused(StartRefusal.AlreadyRunning, "already-running");

        TerminalStart start;
        try
        {
            Directory.CreateDirectory(folder);
            string script = RunWrapper.Build(new RunWrapperInput(title, folder, _shell, menu, action.Action.Id, action.Action.Variant));
            var command = new TerminalCommand(project.Path, title, _shell, script);
            start = await Task.Run(() => _launcher.Launch(command)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DeckleProjectsSource.Log.ActionRunStartFailed(ExceptionTypeName.Of(ex));
            start = TerminalStart.Failed("none", "start-failed");
        }

        if (!start.Started)
        {
            _board.Abort(project.Id);
            DeleteFolder(folder);
            return Refused(StartRefusal.TerminalUnavailable, "terminal-unavailable");
        }

        if (start.UsedFallback)
        {
            _board.NoteFallback(project.Id);
            run = run with { UsedFallback = true };
        }
        DeckleProjectsSource.Log.ActionRunStarted(runId, start.Terminal, start.UsedFallback);

        var watch = new Watch(project.Id, run, folder);
        lock (_gate) _watches[project.Id] = watch;
        if (_watch) _ = Task.Run(() => WatchAsync(watch));
        return new StartOutcome(run, null);
    }

    public bool TryShowTerminal(string projectId, ActionRef? action = null)
    {
        ActionRun? run = _board.ActiveRun(projectId);
        if (run is not null && (action is null || run.Action == action)) return _finder.Show(run.Title);
        return action is not null && EndedTerminalTitle(projectId, action) is { } title && _finder.Show(title);
    }

    public bool TerminalIsOpen(string projectId, ActionRef action) =>
        EndedTerminalTitle(projectId, action) is { } title && _finder.Exists(title);

    public IReadOnlySet<ActionRef> ActionsWithOpenTerminal(string projectId, IEnumerable<ActionRef> actions)
    {
        var titles = new Dictionary<ActionRef, string>();
        foreach (ActionRef action in actions)
            if (EndedTerminalTitle(projectId, action) is { } title) titles[action] = title;
        if (titles.Count == 0) return new HashSet<ActionRef>();

        IReadOnlySet<string> open = _finder.ExistingAmong(titles.Values);
        return titles.Where(t => open.Contains(t.Value)).Select(t => t.Key).ToHashSet();
    }

    private string? EndedTerminalTitle(string projectId, ActionRef action) =>
        _board.LastResult(projectId, action) is { Outcome: RunOutcome.Succeeded or RunOutcome.Failed } result
            ? result.TerminalTitle
            : null;

    internal int PollOnce()
    {
        Watch[] watches;
        lock (_gate) watches = [.. _watches.Values];
        foreach (Watch watch in watches) Evaluate(watch);
        lock (_gate) return _watches.Count;
    }

    private async Task WatchAsync(Watch watch)
    {
        using var timer = new PeriodicTimer(PollInterval, _clock);
        try
        {
            while (await timer.WaitForNextTickAsync(_stop.Token).ConfigureAwait(false))
            {
                if (Evaluate(watch)) return;
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private bool Evaluate(Watch watch)
    {
        string resultFile = Path.Combine(watch.Folder, RunWrapper.ResultFile);
        if (TryReadNumber(resultFile, out int code))
        {
            Finish(watch, code == 0 ? RunOutcome.Succeeded : RunOutcome.Failed, code);
            return true;
        }

        if (watch.ProcessId is null && TryReadNumber(Path.Combine(watch.Folder, RunWrapper.StartedFile), out int pid))
            watch.ProcessId = pid;

        if (watch.ProcessId is int shellId)
        {
            if (_probe.IsAlive(shellId)) return false;

            if (TryReadNumber(resultFile, out code))
            {
                Finish(watch, code == 0 ? RunOutcome.Succeeded : RunOutcome.Failed, code);
                return true;
            }
            TimeSpan elapsed = _clock.GetUtcNow() - watch.Run.StartedAt;
            DeckleProjectsSource.Log.ActionRunClosedEarly(watch.Run.RunId, (long)elapsed.TotalMilliseconds);
            Finish(watch, RunOutcome.Closed, null);
            return true;
        }

        if (_clock.GetUtcNow() - watch.Run.StartedAt > StartTimeout)
        {
            Finish(watch, RunOutcome.NotStarted, null);
            return true;
        }
        return false;
    }

    private void Finish(Watch watch, RunOutcome outcome, int? code)
    {
        lock (_gate)
        {
            if (!_watches.Remove(watch.ProjectId)) return;
        }
        DateTimeOffset now = _clock.GetUtcNow();
        _board.End(watch.ProjectId, outcome, code, now);
        DeckleProjectsSource.Log.ActionRunEnded(
            watch.Run.RunId, outcome.ToString(), code ?? -1, (long)(now - watch.Run.StartedAt).TotalMilliseconds);
        DeleteFolder(watch.Folder);
    }

    private static bool TryReadNumber(string path, out int value)
    {
        value = 0;
        try
        {
            return File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), out value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private StartOutcome Refused(StartRefusal refusal, string reason)
    {
        DeckleProjectsSource.Log.ActionRunNotStarted(reason);
        return new StartOutcome(null, refusal);
    }

    private void DeleteStaleRuns()
    {
        try
        {
            if (!Directory.Exists(_runsFolder)) return;
            DateTime limit = (_clock.GetUtcNow() - StaleAfter).UtcDateTime;
            foreach (string folder in Directory.EnumerateDirectories(_runsFolder))
            {
                if (Directory.GetLastWriteTimeUtc(folder) < limit) DeleteFolder(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void DeleteFolder(string folder)
    {
        try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Dispose() => _stop.Cancel();
}
