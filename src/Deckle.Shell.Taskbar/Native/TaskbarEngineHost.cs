using System.Diagnostics;

namespace Deckle.Shell.Taskbar;

// Runs the native engine from Deckle's side for one target process: keeps the
// versioned copy of the DLL, serves the target's pipe, injects the DLL, injects
// again when the target is rebuilt, and stops the engine on request. One host
// per target (TaskbarTarget): the taskbar and the Start menu each get their own.
//
// How a target is found again after it was rebuilt:
//   - explorer: Windows broadcasts TaskbarCreated each time it builds its
//     taskbar (TaskbarCreatedListener), which is an event, not a poll.
//   - the Start menu host: Windows kills and relaunches StartMenuExperienceHost
//     now and then, and announces nothing a normal user can listen to (a WMI or
//     ETW process-start trace needs administrator rights). So the host waits on
//     the live process's handle, which costs nothing while it runs, and when the
//     process is gone it looks for the new one every few seconds until it
//     appears. The look is one process-list read; the cadence is the slow part.
//   - an app (Windows' Settings): the same watch. Its process is born each time
//     the person opens the app, so the wait for it is the usual state, and the
//     owner cuts it short when a window comes forward (LookNow): the engine
//     then arrives while the app still draws its first page.
//
// TaskbarCustomizer creates one per target in the app; the development console
// (Deckle.Shell.Taskbar.Harness) creates them directly.
internal sealed class TaskbarEngineHost : ITaskbarEngine
{
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(10);

    // How often a missing target process is looked for, and the longest wait
    // after a failed injection (it doubles from the first up to the second).
    private static readonly TimeSpan _appearancePoll = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan _retryCeiling = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan _perThreadWait = TimeSpan.FromMilliseconds(400);

    // An app that has just appeared is still starting: its threads have no
    // message queue yet. For its first seconds a new try comes this often, so
    // the engine arrives as soon as the app can take it; after that the wait
    // doubles to the ceiling, as for the Start menu host.
    private static readonly TimeSpan _appStartRetry = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan _appStartSpan = TimeSpan.FromSeconds(4);

    // After LookNow the app is looked for this often, for this long: the window
    // that came forward is the app's frame, which Windows shows before the
    // app's own process is born.
    private static readonly TimeSpan _quickLook = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan _quickLookSpan = TimeSpan.FromSeconds(3);

    // How long an app's process is given to end once its pipe closed, before
    // the loss is read as the engine dropped by a process still alive.
    private static readonly TimeSpan _exitWait = TimeSpan.FromSeconds(2);

    private readonly string _sourceDllPath;
    private readonly VersionedNativeCopy _copy;
    private readonly TaskbarPipeServer _server;
    private readonly TaskbarTarget _target;
    private readonly string? _instance;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly object _gate = new();
    private readonly InjectionBreaker _breaker;
    private readonly SemaphoreSlim _look = new(0, 1);
    private readonly TimeProvider _time;
    private long _lookAskedAt;          // a TimeProvider timestamp; 0 before the first LookNow
    private Process? _connectedApp;     // the app the DLL said hello from, kept to read how it ended
    private TaskbarCreatedListener? _listener;
    private Task? _serverTask;
    private Task? _watchTask;
    private string _loadedPath = "";
    private int _targetPid;
    private volatile bool _stopRequested;
    private volatile string? _stopOutcome;   // "parked" or "unloaded", as the DLL said; null until it says
    private TaskCompletionSource _disconnected = NewSignal();

    /// <param name="sourceDllPath">The DLL next to the app; the host loads its versioned copy.</param>
    /// <param name="copy">Where the versioned copies live.</param>
    /// <param name="target">The process to customize; its pipe and injection route follow from it.</param>
    /// <param name="server">The pipe server to serve; null creates the target's own. The host owns it.</param>
    /// <param name="instance">
    /// A side instance's name (the development console), which gives its engine a pipe of its
    /// own beside the app's; null for the app. Its copy must live under a root of its own.
    /// </param>
    /// <param name="time">The clock the injection breaker reads; null is the system's.</param>
    public TaskbarEngineHost(string sourceDllPath, VersionedNativeCopy copy, TaskbarTarget target,
        TaskbarPipeServer? server = null, string? instance = null, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _breaker = new InjectionBreaker(_time);
        _target = target;
        _sourceDllPath = sourceDllPath;
        _copy = copy;
        _instance = instance;
        _server = server ?? new TaskbarPipeServer(TaskbarPipeServer.NameFor(target, instance), target.Packaged);
        _server.MessageReceived += OnMessage;
        _server.ClientConnected += () => _disconnected = NewSignal();
        _server.ClientDisconnected += OnDisconnected;
    }

    /// <summary>Every message from the DLL, after the host has logged it.</summary>
    public event Action<NativeMessage>? MessageReceived;

    /// <summary>Raised when the DLL's pipe closes, after the host has logged it.</summary>
    public event Action? Disconnected;

    /// <summary>The path explorer was asked to load.</summary>
    public string LoadedPath => _loadedPath;

    public TaskbarTarget Target => _target;

    /// <summary>The target process the DLL said hello from; 0 before.</summary>
    public int TargetProcessId => _targetPid;

    /// <summary>
    /// Whether the DLL said it stopped (parked or unloading) before its pipe closed.
    /// </summary>
    public bool StopConfirmed => _stopOutcome is not null;

    public bool IsConnected => _server.IsConnected;

    public bool HeldOff => _breaker.IsOpen;

    /// <summary>
    /// Copies the DLL, sweeps the old copies, starts serving the pipe and
    /// injects once; then keeps the engine in the target (TaskbarCreated for
    /// explorer, the process watch for the Start menu). Returns the first
    /// injection's outcome; for the Start menu that is a failure when the host
    /// is not running yet, and the watch injects as soon as it is. An app is
    /// left to the watch from the start: it is usually not running.
    /// </summary>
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

        InjectionResult first = _target.Kind == TaskbarTargetKind.App
            ? InjectionResult.Failed("find_process", 0)
            : Inject("startup");
        _watchTask = Task.Run(() => WatchProcessAsync(_cancellation.Token));
        return first;
    }

    /// <summary>Injects the DLL into the target as it is now. Safe to call again.</summary>
    public InjectionResult Inject(string trigger) => Inject(trigger, quiet: false);

    /// <summary>
    /// The target may have just appeared: the watch looks for it now instead of
    /// at its next poll. Costs nothing when the engine is already there.
    /// </summary>
    public void LookNow()
    {
        Volatile.Write(ref _lookAskedAt, _time.GetTimestamp());
        try { _look.Release(); }
        catch (SemaphoreFullException) { }   // a look is already asked for
    }

    // `quiet` keeps a failure out of the log: a try on an app that is still starting.
    private InjectionResult Inject(string trigger, bool quiet)
    {
        lock (_gate)
        {
            // The target died several times in a row just after it received the
            // engine: sending it again would only kill it again. Said once in
            // the log, when the breaker opened.
            if (_breaker.IsOpen) return InjectionResult.Failed("held_off", 0);

            InjectionResult result = _target.Kind == TaskbarTargetKind.Explorer
                ? TaskbarHookInjector.Inject(_loadedPath)
                : InjectIntoProcess();
            if (result.Succeeded)
            {
                _breaker.Injected();
                DeckleShellTaskbarSource.Log.NativeEngineInjected($"{_target.Kind}:{trigger}");
            }
            else if (!quiet)
                DeckleShellTaskbarSource.Log.NativeEngineUnavailable($"{_target.Kind}:{result.Step}", result.Win32Error);
            return result;
        }
    }

    private InjectionResult InjectIntoProcess()
    {
        using Process? process = FindTargetProcess();
        if (process is null) return InjectionResult.Failed("find_process", 0);
        return TaskbarHookInjector.InjectIntoThreads(
            _loadedPath, process.Id, () => _server.IsConnected, _perThreadWait, _target.ElementSource);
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

    // Keeps the engine in a process that Windows may kill and relaunch: injects
    // when the process is there and the DLL is not connected, then sleeps on the
    // process handle until it exits. Runs until the host is disposed or the
    // engine was stopped on purpose.
    private async Task WatchProcessAsync(CancellationToken cancellation)
    {
        bool app = _target.Kind == TaskbarTargetKind.App;
        TimeSpan firstRetry = app ? _appStartRetry : _appearancePoll;
        TimeSpan retry = firstRetry;
        int seenProcessId = 0;
        long seenAt = 0;
        int refusalSaidFor = 0;   // the process whose refusal the log already holds
        try
        {
            while (!cancellation.IsCancellationRequested && !_stopRequested && !_breaker.IsOpen)
            {
                using Process? process = FindTargetProcess();
                if (process is null)
                {
                    // The poll, cut short by LookNow and quick for a moment after it.
                    long asked = Volatile.Read(ref _lookAskedAt);
                    bool justAsked = asked != 0 && _time.GetElapsedTime(asked) < _quickLookSpan;
                    await _look.WaitAsync(justAsked ? _quickLook : _appearancePoll, cancellation).ConfigureAwait(false);
                    continue;
                }

                if (process.Id != seenProcessId)
                {
                    seenProcessId = process.Id;
                    seenAt = _time.GetTimestamp();
                    retry = firstRetry;
                }

                if (!_server.IsConnected)
                {
                    // An app's tries while it starts fail as a matter of course and
                    // say nothing; past its start, a failure is worth a line. One
                    // line per process: a process that keeps refusing (an app
                    // Windows holds in the background, with no thread that takes a
                    // hook) is one incident, tried again in silence.
                    bool starting = app && _time.GetElapsedTime(seenAt) < _appStartSpan;
                    bool quiet = starting || refusalSaidFor == process.Id;
                    InjectionResult result = await Task.Run(() => Inject("process_started", quiet), cancellation).ConfigureAwait(false);
                    if (!result.Succeeded)
                    {
                        if (!quiet) refusalSaidFor = process.Id;
                        // The host may still be starting (no message queue yet); try again, slower each time.
                        await Task.Delay(retry, cancellation).ConfigureAwait(false);
                        if (!starting) retry = TimeSpan.FromTicks(Math.Min(retry.Ticks * 2, _retryCeiling.Ticks));
                        continue;
                    }
                    retry = firstRetry;
                }

                try { await process.WaitForExitAsync(cancellation).ConfigureAwait(false); }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    await Task.Delay(_appearancePoll, cancellation).ConfigureAwait(false);   // no handle to wait on: look again
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    public Task<bool> SendAsync(string json, CancellationToken cancellation = default) =>
        _server.SendAsync(json, cancellation);

    /// <summary>
    /// Asks the DLL to restore everything and end its session, and waits for
    /// its pipe to close. True when the DLL said it stopped: it parks in the
    /// target (the usual case, once XAML Diagnostics answered there) or
    /// unloads (when they never did). A parked engine is the one the next
    /// injection wakes: XAML Diagnostics are never initialized twice in one
    /// process (native residency.h says why).
    /// </summary>
    public async Task<bool> StopEngineAsync()
    {
        _stopRequested = true;
        if (!_server.IsConnected) return false;

        Task closed = _disconnected.Task;
        // A failed send still waits: the DLL may have left on its own a moment ago.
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
                if (_target.Kind == TaskbarTargetKind.App) Remember(hello.ProcessId);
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

    // The engine that answers may be a copy an earlier Deckle left parked in
    // the target: it stays until the target process restarts, whatever build
    // this Deckle offers. The versioned folder names the build.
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

    private string TargetName => _target.LogName;

    private void OnDisconnected()
    {
        DeckleShellTaskbarSource.Log.NativeEngineDisconnected(_stopOutcome ?? "lost");

        // A loss Deckle did not ask for: the target died, or dropped the
        // engine. An engine that leaves without a word during a stop is not one.
        bool crashed = _target.Kind != TaskbarTargetKind.App || AppEndedInACrash();
        if (_stopOutcome is null && !_stopRequested && crashed && _breaker.Lost())
        {
            DeckleShellTaskbarSource.Log.NativeEngineHeldOff(
                TargetName, InjectionBreaker.MaxQuickLosses, (int)InjectionBreaker.QuickLoss.TotalSeconds);
        }

        _disconnected.TrySetResult();
        Disconnected?.Invoke();
    }

    // Holds the app's process open from its hello, so its exit code can still
    // be read once it is gone.
    private void Remember(int processId)
    {
        Process? process = null;
        try
        {
            process = Process.GetProcessById(processId);
            _ = process.SafeHandle;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            process?.Dispose();
            process = null;
        }
        Interlocked.Exchange(ref _connectedApp, process)?.Dispose();
    }

    // An app's process ends each time the person closes its window, which is
    // no fault and must never count toward the breaker. A crash is told from
    // it by the exit code: Windows ends a crashed process with the NTSTATUS of
    // its failure (0xC0000005 and its kin), a closed app with a small number.
    // When that cannot be read, or the process is still alive after losing the
    // engine, the loss counts as it does for explorer.
    private bool AppEndedInACrash()
    {
        using Process? process = Interlocked.Exchange(ref _connectedApp, null);
        if (process is null) return true;
        try
        {
            if (!process.WaitForExit(_exitWait)) return true;
            return IsCrashExitCode(process.ExitCode);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return true;
        }
    }

    // The error half of the NTSTATUS range (severity 3, 0xC0000000 and above).
    internal static bool IsCrashExitCode(int exitCode) => unchecked((uint)exitCode) >= 0xC0000000;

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
        Interlocked.Exchange(ref _connectedApp, null)?.Dispose();
        _cancellation.Dispose();
    }
}


