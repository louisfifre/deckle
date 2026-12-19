using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Shell.Taskbar;

public sealed class TaskbarCustomizer : IAsyncDisposable
{
    private static readonly Lazy<TaskbarCustomizer> _instance = new(() => new TaskbarCustomizer());
    public static TaskbarCustomizer Instance => _instance.Value;

    private readonly Func<TaskbarSettings> _settings;
    private readonly Func<bool> _isBarVertical;
    private readonly Func<TaskbarTarget, ITaskbarEngine> _createEngine;
    private readonly Func<string, string, Task<FunctionLookup>> _findFunction;
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly object _stateGate = new();
    private readonly TargetState _explorer = new(TaskbarTarget.Explorer);
    private readonly TargetState _startMenu = new(TaskbarTarget.StartMenu);

    private TaskbarCustomization _wanted = new();
    private IReadOnlyDictionary<TaskbarPart, TaskbarProblem> _problems = new Dictionary<TaskbarPart, TaskbarProblem>();
    private readonly PatchProblem _thickness = new();
    private readonly PatchProblem _thumbnails = new();
    private string _loggedParts = "none";
    private bool _loggedCompactTrayLeftOut;
    private bool _loggedCompactTaskButtonsLeftOut;
    private bool _stopped;
    private bool _loggedUnsupported;
    private readonly TaskbarSupport _support;

    private TaskbarCustomizer()
        : this(() => TaskbarSettingsService.Instance.Current, TaskbarOrientation.IsVertical, CreateHost)
    {
    }

    internal TaskbarCustomizer(
        Func<TaskbarSettings> settings, Func<bool> isBarVertical, Func<TaskbarTarget, ITaskbarEngine> createEngine,
        Func<string, string, Task<FunctionLookup>>? findFunction = null, TaskbarSupport? support = null)
    {
        _support = support ?? TaskbarPlatformGate.Current;
        _settings = settings;
        _isBarVertical = isBarVertical;
        _createEngine = createEngine;
        _findFunction = findFunction ?? ((module, symbol) => ExplorerFunctionLocator.Instance.FindAsync(module, symbol));
    }

    public IReadOnlyDictionary<TaskbarPart, TaskbarProblem> Problems
    {
        get { lock (_stateGate) return _problems; }
    }

    public event Action? ProblemsChanged;

    public void Reconcile(string trigger) => _ = Task.Run(() => ReconcileAsync(trigger));

    internal async Task ReconcileAsync(string trigger)
    {
        await _turn.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_stopped) return;

            if (_support != TaskbarSupport.Supported)
            {
                if (!_loggedUnsupported)
                {
                    _loggedUnsupported = true;
                    DeckleShellTaskbarSource.Log.TaskbarEngineUnsupported(TaskbarPlatformGate.LogReason(_support)!);
                }
                return;
            }

            bool vertical = _isBarVertical();
            TaskbarSettings settings = _settings();
            TaskbarCustomization wanted = TaskbarCustomization.From(settings, vertical);
            lock (_stateGate) _wanted = wanted;
            LogWanted(settings, wanted);

            ExplorerFunction? frameSize = await FindFunctionAsync(
                wanted.BarThickness is not null, _thickness,
                TaskbarDocumentBuilder.FrameSizeModule, TaskbarDocumentBuilder.FrameSizeSymbol).ConfigureAwait(false);
            ExplorerFunction? thumbnailSize = await FindFunctionAsync(
                wanted.Thumbnails is not null, _thumbnails,
                TaskbarDocumentBuilder.ThumbnailSizeModule, TaskbarDocumentBuilder.ThumbnailSizeSymbol).ConfigureAwait(false);
            await ApplyAsync(_explorer, wanted.CustomizesExplorer, () => TaskbarDocumentBuilder.Build(wanted, frameSize, thumbnailSize)).ConfigureAwait(false);
            await ApplyAsync(_startMenu, wanted.CustomizesStartMenu, () => TaskbarDocumentBuilder.BuildStartMenu(wanted)).ConfigureAwait(false);
            RecomputeProblems();
        }
        catch (Exception exception)
        {
            DeckleShellTaskbarSource.Log.TaskbarCustomizerFailed(trigger, ExceptionTypeName.Of(exception));
        }
        finally
        {
            _turn.Release();
        }
    }

    public async Task ShutdownAsync()
    {
        await _turn.WaitAsync().ConfigureAwait(false);
        try
        {
            _stopped = true;
            await Task.WhenAll(StopAsync(_explorer), StopAsync(_startMenu)).ConfigureAwait(false);
            lock (_stateGate) _wanted = new TaskbarCustomization();
            RecomputeProblems();
        }
        finally
        {
            _turn.Release();
        }
    }

    public ValueTask DisposeAsync() => new(ShutdownAsync());

    private async Task<ExplorerFunction?> FindFunctionAsync(bool wanted, PatchProblem patch, string module, string symbol)
    {
        if (!wanted)
        {
            lock (_stateGate) patch.Lookup = null;
            return null;
        }

        FunctionLookup lookup = await _findFunction(module, symbol).ConfigureAwait(false);
        lock (_stateGate)
        {
            patch.Lookup = lookup.Function is not null ? null
                : lookup.FunctionGone ? TaskbarProblem.NotApplied
                : lookup.DownloadFailed ? TaskbarProblem.NeedsDownload
                : TaskbarProblem.Error;
        }
        return lookup.Function;
    }

    private async Task ApplyAsync(TargetState process, bool wanted, Func<string> buildDocument)
    {
        if (!wanted)
        {
            await StopAsync(process).ConfigureAwait(false);
            return;
        }

        if (process.Engine is null && !TryStart(process)) return;
        ITaskbarEngine engine = process.Engine!;

        if (!engine.IsConnected && process.Unavailable && process.Target.Kind == TaskbarTargetKind.Explorer)
            process.Unavailable = !engine.Inject("retry").Succeeded;

        if (!engine.IsConnected) return;

        string document = buildDocument();
        if (document == process.SentDocument) return;

        lock (_stateGate) process.Status = null;
        int connection = Volatile.Read(ref process.Connection);
        bool sent = await engine.SendAsync(NativeCommand.Apply(document)).ConfigureAwait(false);
        if (sent && connection == Volatile.Read(ref process.Connection)) process.SentDocument = document;
    }

    private bool TryStart(TargetState process)
    {
        ITaskbarEngine? created = null;
        try
        {
            ITaskbarEngine engine = created = _createEngine(process.Target);
            engine.MessageReceived += message => OnMessage(process, engine, message);
            engine.Disconnected += () => OnDisconnected(process, engine);
            process.Engine = engine;
            process.SentDocument = null;

            InjectionResult first = engine.Start();
            process.Unavailable = !first.Succeeded && process.Target.Kind == TaskbarTargetKind.Explorer;
            return true;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            DeckleShellTaskbarSource.Log.NativeEngineUnavailable(
                $"{process.Target.Kind}:{ExceptionTypeName.Of(exception)}", 0, exception.HResult);
            process.Engine = null;
            process.Unavailable = true;
            if (created is not null) _ = created.DisposeAsync().AsTask();
            return false;
        }
    }

    private async Task StopAsync(TargetState process)
    {
        ITaskbarEngine? engine = process.Engine;
        process.Engine = null;
        process.SentDocument = null;
        process.Unavailable = false;
        lock (_stateGate) process.Status = null;
        if (engine is null) return;

        bool connected = engine.IsConnected;
        bool stopped = await engine.StopEngineAsync().ConfigureAwait(false);
        if (connected && !stopped)
            DeckleShellTaskbarSource.Log.TaskbarEngineStopUnconfirmed(process.Target.Kind == TaskbarTargetKind.Explorer ? "explorer" : "start_menu");
        await engine.DisposeAsync().ConfigureAwait(false);
    }

    private void OnMessage(TargetState process, ITaskbarEngine engine, NativeMessage message)
    {
        if (!ReferenceEquals(process.Engine, engine)) return;

        switch (message)
        {
            case NativeHello:
                Interlocked.Increment(ref process.Connection);
                lock (_stateGate)
                {
                    process.Status = null;
                    if (process == _explorer) _thickness.Engine = _thumbnails.Engine = null;
                }
                process.Unavailable = false;
                process.SentDocument = null;
                _ = Task.Run(() => ReconcileAsync("engine_connected"));
                break;
            case NativeStatus status:
                lock (_stateGate) process.Status = status;
                RecomputeProblems();
                break;
            case NativeLogRecord record when record.Fields.TryGetValue("id", out string? id) && PatchOf(id) is (var patch, var prefix):
                if (!record.Event.StartsWith(prefix, StringComparison.Ordinal)) break;
                TaskbarProblem? problem = record.Event[prefix.Length..] switch
                {
                    "applied" or "restored" => null,
                    "skipped" => TaskbarProblem.NotApplied,
                    _ => TaskbarProblem.Error,
                };
                lock (_stateGate) patch.Engine = problem;
                RecomputeProblems();
                break;
        }
    }

    private (PatchProblem Patch, string Prefix)? PatchOf(string id) => id switch
    {
        TaskbarDocumentBuilder.BarThicknessId => (_thickness, "constant_return_"),
        TaskbarDocumentBuilder.ThumbnailBoxId => (_thumbnails, "thumbnail_box_"),
        _ => null,
    };

    private sealed class PatchProblem
    {
        public TaskbarProblem? Lookup;
        public TaskbarProblem? Engine;
        public TaskbarProblem? Current => Lookup ?? Engine;
    }

    private void OnDisconnected(TargetState process, ITaskbarEngine engine)
    {
        if (!ReferenceEquals(process.Engine, engine)) return;
        process.SentDocument = null;
        if (engine.HeldOff) process.Unavailable = true;
        lock (_stateGate) process.Status = null;
        RecomputeProblems();
    }

    private void RecomputeProblems()
    {
        IReadOnlyDictionary<TaskbarPart, TaskbarProblem> previous;
        IReadOnlyDictionary<TaskbarPart, TaskbarProblem> next;
        lock (_stateGate)
        {
            next = TaskbarProblemReader.Read(_wanted,
                _explorer.Status, _explorer.Unavailable, _startMenu.Status, _startMenu.Unavailable,
                _thickness.Current, _thumbnails.Current);
            previous = _problems;
            if (SameProblems(previous, next)) return;
            _problems = next;
        }

        foreach ((TaskbarPart part, TaskbarProblem problem) in next)
        {
            if (!previous.TryGetValue(part, out TaskbarProblem known) || known != problem)
                DeckleShellTaskbarSource.Log.TaskbarPartNotInEffect(part.ForLog(), ProblemName(problem));
        }
        foreach (TaskbarPart part in previous.Keys)
        {
            if (!next.ContainsKey(part)) DeckleShellTaskbarSource.Log.TaskbarPartProblemEnded(part.ForLog());
        }

        ProblemsChanged?.Invoke();
    }

    private static bool SameProblems(
        IReadOnlyDictionary<TaskbarPart, TaskbarProblem> a, IReadOnlyDictionary<TaskbarPart, TaskbarProblem> b) =>
        a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out TaskbarProblem other) && other == pair.Value);

    private static string ProblemName(TaskbarProblem problem) => problem switch
    {
        TaskbarProblem.NotApplied => "not_applied",
        TaskbarProblem.Contested => "contested",
        TaskbarProblem.NeedsDownload => "needs_download",
        _ => "error",
    };

    private void LogWanted(TaskbarSettings settings, TaskbarCustomization wanted)
    {
        string parts = string.Join(',', TaskbarProblemReader.WantedParts(wanted).Select(part => part.ForLog()));
        if (parts.Length == 0) parts = "none";
        if (parts != _loggedParts)
        {
            _loggedParts = parts;
            DeckleShellTaskbarSource.Log.TaskbarPartsChanged(parts);
        }

        bool leftOut = settings.CompactTray && wanted.TrayIconPitch is null;
        if (leftOut != _loggedCompactTrayLeftOut)
        {
            _loggedCompactTrayLeftOut = leftOut;
            if (leftOut)
                DeckleShellTaskbarSource.Log.TaskbarPartSkipped(TaskbarPart.CompactTray.ForLog(), "taskbar_horizontal");
        }

        bool buttonsLeftOut = settings.CompactTaskButtons && wanted.TaskButtonPitch is null;
        if (buttonsLeftOut != _loggedCompactTaskButtonsLeftOut)
        {
            _loggedCompactTaskButtonsLeftOut = buttonsLeftOut;
            if (buttonsLeftOut)
                DeckleShellTaskbarSource.Log.TaskbarPartSkipped(TaskbarPart.CompactTaskButtons.ForLog(), "taskbar_horizontal");
        }
    }

    private static ITaskbarEngine CreateHost(TaskbarTarget target)
    {
        string source = Path.Combine(AppContext.BaseDirectory, VersionedNativeCopy.DllName);
        if (!File.Exists(source)) throw new FileNotFoundException("The taskbar engine is not next to the app.", source);
        return new TaskbarEngineHost(source, new VersionedNativeCopy(VersionedNativeCopy.DefaultRoot()), target);
    }

    private sealed class TargetState(TaskbarTarget target)
    {
        public TaskbarTarget Target { get; } = target;
        public volatile ITaskbarEngine? Engine;
        public volatile string? SentDocument;
        public volatile bool Unavailable;
        public int Connection;
        public NativeStatus? Status;
    }
}
