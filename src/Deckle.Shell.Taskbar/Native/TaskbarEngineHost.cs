using System.Diagnostics;

namespace Deckle.Shell.Taskbar;

// StartMenuExperienceHost restarts raise no event a normal user can hear (WMI and ETW process traces need admin).
internal sealed class TaskbarEngineHost : ITaskbarEngine
{
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan _appearancePoll = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan _retryCeiling = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan _perThreadWait = TimeSpan.FromMilliseconds(400);

    private readonly string _sourceDllPath;
    private readonly VersionedNativeCopy _copy;
    private readonly TaskbarPipeServer _server;
    private readonly TaskbarTarget _target;
    private readonly string? _instance;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly object _gate = new();
    private readonly InjectionBreaker _breaker;
    private TaskbarCreatedListener? _listener;
    private Task? _serverTask;
    private Task? _watchTask;
    private string _loadedPath = "";
    private int _targetPid;
    private volatile bool _stopRequested;
    private volatile string? _stopOutcome;
    private TaskCompletionSource _disconnected = NewSignal();

    public TaskbarEngineHost(string sourceDllPath, VersionedNativeCopy copy, TaskbarTarget target,
        TaskbarPipeServer? server = null, string? instance = null, TimeProvider? time = null)
    {
        _breaker = new InjectionBreaker(time ?? TimeProvider.System);
        _target = target;
        _sourceDllPath = sourceDllPath;
        _copy = copy;
        _instance = instance;
        _server = server ?? new TaskbarPipeServer(TaskbarPipeServer.NameFor(target, instance), target.Packaged);
        _server.MessageReceived += OnMessage;
        _server.ClientConnected += () => _disconnected = NewSignal();
        _server.ClientDisconnected += OnDisconnected;
    }

    public event Action<NativeMessage>? MessageReceived;

    public event Action? Disconnected;

    public string LoadedPath => _loadedPath;

    public TaskbarTarget Target => _target;

    public int TargetProcessId => _targetPid;

    public bool StopConfirmed => _stopOutcome is not null;

    public bool IsConnected => _server.IsConnected;

    public bool HeldOff => _breaker.IsOpen;

    public InjectionResult Start()
    {
        _loadedPath = _copy.Ensure(_sourceDllPath);
        _copy.Sweep(_loadedPath);
        VersionedNativeCopy.WriteInstance(_loadedPath, _instance);
        if (_target.Packaged) VersionedNativeCopy.GrantPackagedAccess(_loadedPath);

        _serverTask = Task.Run(() => _server.RunAsync(_cancellation.Token));
        if (_target.Kind == TaskbarTargetKind.Explorer)
        {
            _listener = new TaskbarCreatedListener(() => Inject("explorer_restart"));
            return Inject("startup");
        }

        InjectionResult first = Inject("startup");
        _watchTask = Task.Run(() => WatchProcessAsync(_cancellation.Token));
        return first;
    }

    public InjectionResult Inject(string trigger)
    {
        lock (_gate)
        {
            if (_breaker.IsOpen) return InjectionResult.Failed("held_off", 0);

            InjectionResult result = _target.Kind == TaskbarTargetKind.Explorer
                ? TaskbarHookInjector.Inject(_loadedPath)
                : InjectIntoProcess();
            if (result.Succeeded)
            {
                _breaker.Injected();
                DeckleShellTaskbarSource.Log.NativeEngineInjected($"{_target.Kind}:{trigger}");
            }
            else
                DeckleShellTaskbarSource.Log.NativeEngineUnavailable($"{_target.Kind}:{result.Step}", result.Win32Error, 0);
            return result;
        }
    }

    private InjectionResult InjectIntoProcess()
    {
        using Process? process = FindTargetProcess();
        if (process is null) return InjectionResult.Failed("find_process", 0);
        return TaskbarHookInjector.InjectIntoThreads(_loadedPath, process.Id, () => _server.IsConnected, _perThreadWait);
    }

    private Process? FindTargetProcess()
    {
        Process? found = null;
        foreach (Process candidate in Process.GetProcessesByName(_target.ProcessName))
        {
            bool usable = found is null && !HasExited(candidate);
            if (usable) found = candidate; else candidate.Dispose();
        }
        return found;
    }

    private static bool HasExited(Process process)
    {
        try { return process.HasExited; }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception) { return true; }
    }

    private async Task WatchProcessAsync(CancellationToken cancellation)
    {
        TimeSpan retry = _appearancePoll;
        try
        {
            while (!cancellation.IsCancellationRequested && !_stopRequested && !_breaker.IsOpen)
            {
                using Process? process = FindTargetProcess();
                if (process is null)
                {
                    await Task.Delay(_appearancePoll, cancellation).ConfigureAwait(false);
                    continue;
                }

                if (!_server.IsConnected)
                {
                    InjectionResult result = await Task.Run(() => Inject("process_started"), cancellation).ConfigureAwait(false);
                    if (!result.Succeeded)
                    {
                        await Task.Delay(retry, cancellation).ConfigureAwait(false);
                        retry = TimeSpan.FromTicks(Math.Min(retry.Ticks * 2, _retryCeiling.Ticks));
                        continue;
                    }
                    retry = _appearancePoll;
                }

                try { await process.WaitForExitAsync(cancellation).ConfigureAwait(false); }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    await Task.Delay(_appearancePoll, cancellation).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    public Task<bool> SendAsync(string json, CancellationToken cancellation = default) =>
        _server.SendAsync(json, cancellation);

    // XAML Diagnostics are never initialized twice in one process, so a stopped engine parks in its target for reuse.
    public async Task<bool> StopEngineAsync()
    {
        _stopRequested = true;
        if (!_server.IsConnected) return false;

        Task closed = _disconnected.Task;
        await _server.SendAsync(NativeCommand.Stop).ConfigureAwait(false);
        await Task.WhenAny(closed, Task.Delay(_stopTimeout)).ConfigureAwait(false);
        return StopConfirmed;
    }

    private void OnMessage(NativeMessage message)
    {
        switch (message)
        {
            case NativeHello hello:
                _targetPid = hello.ProcessId;
                _stopOutcome = null;
                DeckleShellTaskbarSource.Log.NativeEngineConnected(hello.ProcessId, hello.Protocol);
                ReportResidentBuild(hello.ModulePath);
                break;
            case NativeLogRecord record:
                if (record.Event is "parked" or "parked_unreachable") _stopOutcome = "parked";
                else if (record.Event == "unloading") _stopOutcome = "unloaded";
                NativeLogRelay.Relay(record);
                break;
        }
        MessageReceived?.Invoke(message);
    }

    private void ReportResidentBuild(string modulePath)
    {
        string resident = BuildOf(modulePath);
        string offered = BuildOf(_loadedPath);
        if (resident.Length == 0 || offered.Length == 0) return;
        if (!string.Equals(resident, offered, StringComparison.OrdinalIgnoreCase))
            DeckleShellTaskbarSource.Log.NativeEngineBuildMismatch(TargetName, resident, offered);
    }

    internal static string BuildOf(string dllPath)
    {
        if (string.IsNullOrEmpty(dllPath)) return "";
        string? folder = Path.GetDirectoryName(dllPath);
        return string.IsNullOrEmpty(folder) ? "" : Path.GetFileName(folder);
    }

    private string TargetName => _target.Kind == TaskbarTargetKind.Explorer ? "explorer" : "start_menu";

    private void OnDisconnected()
    {
        DeckleShellTaskbarSource.Log.NativeEngineDisconnected(_stopOutcome ?? "lost");

        if (_stopOutcome is null && !_stopRequested && _breaker.Lost())
        {
            DeckleShellTaskbarSource.Log.NativeEngineHeldOff(
                TargetName, InjectionBreaker.MaxQuickLosses, (int)InjectionBreaker.QuickLoss.TotalSeconds);
        }

        _disconnected.TrySetResult();
        Disconnected?.Invoke();
    }

    private static TaskCompletionSource NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async ValueTask DisposeAsync()
    {
        _listener?.Dispose();
        _cancellation.Cancel();
        if (_watchTask is not null)
        {
            try { await _watchTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        if (_serverTask is not null)
        {
            try { await _serverTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        await _server.DisposeAsync().ConfigureAwait(false);
        _cancellation.Dispose();
    }
}


