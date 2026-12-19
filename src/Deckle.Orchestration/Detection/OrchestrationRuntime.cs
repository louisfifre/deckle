using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public sealed class OrchestrationRuntime : IDisposable
{
    private readonly OrchestrationSettingsService _settings;
    private readonly IForegroundMonitor _foreground;
    private readonly IProcessStartSource _processStarts;
    private readonly ProcessExitWatch _exitWatch;
    private readonly AppSessionTracker _tracker;
    private readonly IReadOnlyList<IRuleEffect> _effects;

    private readonly Dictionary<string, AppliedProfile> _profiles = new(StringComparer.Ordinal);
    private readonly object _profilesLock = new();

    private readonly object _lifecycle = new();

    private readonly object _reconcileLock = new();

    private volatile bool _started;
    private bool _disposed;
    private bool _processStartsRunning;

    private bool _processStartsRefused;

    private int _reconcilePending;

    private int _reconcileFailing;

    private DetectionStatus _status;

    public static Func<DetectionStatus>? StatusProvider { get; set; }

    public static Action? OpenGeneralSettings { get; set; }

    public OrchestrationRuntime(
        OrchestrationSettingsService settings,
        IForegroundMonitor foreground,
        IProcessStartSource processStarts,
        ProcessExitWatch exitWatch,
        IReadOnlyList<IRuleEffect>? effects = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(foreground);
        ArgumentNullException.ThrowIfNull(processStarts);
        ArgumentNullException.ThrowIfNull(exitWatch);

        _settings = settings;
        _foreground = foreground;
        _processStarts = processStarts;
        _exitWatch = exitWatch;
        _effects = effects ?? [];

        _tracker = new AppSessionTracker(() => _settings.Current.Entries);
        _tracker.ProcessTracked += OnProcessTracked;
        _tracker.SessionStarted += OnSessionStarted;
        _tracker.SessionEnded += OnSessionEnded;
        _processStarts.Started += OnProcessStarted;

        _status = new DetectionStatus(
            ProcessTraceAvailable: Environment.IsPrivilegedProcess,
            ForegroundMonitorPresent: foreground is not NullForegroundMonitor);
    }

    public event Action<AppEntry, int>? SessionStarted;

    public event Action<AppEntry>? SessionEnded;

    public event Action? StatusChanged;

    public DetectionStatus Status => Volatile.Read(ref _status);

    public IReadOnlyList<ActiveSession> Sessions => _tracker.Sessions;

    public void Start()
    {
        lock (_lifecycle)
        {
            if (_started || _disposed) return;
            _started = true;
            _foreground.ForegroundChanged += OnForegroundChanged;
            _settings.Changed += RequestReconcile;
        }
        DeckleOrchestrationSource.Log.RuntimeStarted(
            _settings.Current.Entries.Count(e => e.Enabled),
            Environment.IsPrivilegedProcess,
            Status.ForegroundMonitorPresent);
        RequestReconcile();
    }

    public void Reconcile()
    {
        lock (_reconcileLock)
        {
            if (!_started) return;

            IReadOnlyList<AppEntry> entries = _settings.Current.Entries;
            int enabled = entries.Count(e => e.Enabled);

            if (enabled > 0)
            {
                if (!_processStartsRunning && !_processStartsRefused)
                {
                    _processStartsRunning = _processStarts.Start();
                    _processStartsRefused = !_processStartsRunning;
                    SetProcessTraceAvailable(_processStartsRunning);
                }
            }
            else if (_processStartsRunning)
            {
                _processStarts.Stop();
                _processStartsRunning = false;
            }

            _tracker.DropSessionsNotIn(entries);

            int seen = enabled > 0 ? OfferRunningProcesses() : 0;
            DeckleOrchestrationSource.Log.ReconcileDetail(enabled, _processStartsRunning, seen);
        }
    }

    public void Stop()
    {
        lock (_lifecycle)
        {
            if (!_started) return;
            _started = false;
            _foreground.ForegroundChanged -= OnForegroundChanged;
            _settings.Changed -= RequestReconcile;

            RestoreAllProfiles();

            lock (_reconcileLock)
            {
                if (_processStartsRunning) _processStarts.Stop();
                _processStartsRunning = false;

                _tracker.EndAll();
                _exitWatch.UnwatchAll();
            }
        }
        DeckleOrchestrationSource.Log.RuntimeStopped();
    }

    public void Dispose()
    {
        Stop();
        lock (_lifecycle)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _processStarts.Started -= OnProcessStarted;
        _processStarts.Dispose();
        _exitWatch.Dispose();
    }

    private void RequestReconcile()
    {
        if (Interlocked.Exchange(ref _reconcilePending, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ => RunReconcilePass());
    }

    private void RunReconcilePass()
    {
        Volatile.Write(ref _reconcilePending, 0);
        try
        {
            Reconcile();
        }
        catch (Exception ex)
        {
            string site = ex.TargetSite is { } method
                ? $"{method.DeclaringType?.Name}.{method.Name}"
                : "unknown";
            if (Interlocked.Exchange(ref _reconcileFailing, 1) == 0)
            {
                DeckleOrchestrationSource.Log.ReconcileFailed(ExceptionTypeName.Of(ex), ex.Message, site);
            }
            else
            {
                DeckleOrchestrationSource.Log.ReconcileFailedDetail(ExceptionTypeName.Of(ex), ex.Message, site);
            }
            return;
        }
        if (Interlocked.Exchange(ref _reconcileFailing, 0) == 1)
        {
            DeckleOrchestrationSource.Log.ReconcileRecovered();
        }
    }

    private int OfferRunningProcesses()
    {
        int self = Environment.ProcessId;
        int seen = 0;
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == self || process.Id == 0) continue;
                string name;
                try
                {
                    name = process.ProcessName;
                }
                catch (InvalidOperationException ex)
                {
                    DeckleOrchestrationSource.Log.ProcessQuerySkipped(
                        "reconcile", process.Id, ExceptionTypeName.Of(ex), ex.Message);
                    continue;
                }
                _tracker.OnProcessSeen(process.Id, name, ProcessNativeMethods.TryGetImagePath(process.Id));
                seen++;
            }
        }
        return seen;
    }

    private void OnForegroundChanged(ForegroundChange change)
    {
        if (!_started) return;
        _tracker.OnProcessSeen(change.ProcessId, change.ProcessName, change.ExecutablePath);
    }

    private void OnProcessStarted(ProcessStarted started)
    {
        if (!_started) return;
        _tracker.OnProcessSeen(started.ProcessId, started.ProcessName, started.ExecutablePath);
    }

    private void OnProcessTracked(AppEntry entry, int pid) =>
        _exitWatch.Watch(pid, _tracker.OnProcessExited);

    private void OnSessionStarted(AppEntry entry, int pid)
    {
        LogSessionStarted(entry, pid);
        ApplyProfile(entry);
        SessionStarted?.Invoke(entry, pid);
    }

    private void OnSessionEnded(AppEntry entry, SessionEndReason reason)
    {
        LogSessionEnded(entry, reason);
        RestoreProfile(entry.Id);
        SessionEnded?.Invoke(entry);
    }

    private void ApplyProfile(AppEntry entry)
    {
        lock (_profilesLock)
        {
            if (!_started) return;

            if (_profiles.Remove(entry.Id, out AppliedProfile? stale)) stale.Restore();

            AppliedProfile profile = ProfileTransaction.Apply(entry, _effects);
            if (profile.Changes > 0) _profiles[entry.Id] = profile;
        }
    }

    private void RestoreProfile(string entryId)
    {
        lock (_profilesLock)
        {
            if (_profiles.Remove(entryId, out AppliedProfile? profile)) profile.Restore();
        }
    }

    private void RestoreAllProfiles()
    {
        lock (_profilesLock)
        {
            foreach (AppliedProfile profile in _profiles.Values) profile.Restore();
            _profiles.Clear();
        }
    }

    private void SetProcessTraceAvailable(bool available)
    {
        DetectionStatus current = Status;
        if (current.ProcessTraceAvailable == available) return;
        DetectionStatus next = current with { ProcessTraceAvailable = available };
        Volatile.Write(ref _status, next);
        DeckleOrchestrationSource.Log.DetectionStatusChanged(next.ProcessTraceAvailable, next.ForegroundMonitorPresent);
        StatusChanged?.Invoke();
    }

    internal static void LogSessionStarted(AppEntry entry, int pid)
    {
        DeckleOrchestrationSource.Log.SessionStarted(entry.Id, pid);
        DeckleOrchestrationSource.Log.SessionStartedDetail(entry.Id, entry.DisplayName, entry.ProcessName, pid);
    }

    internal static void LogSessionEnded(AppEntry entry, SessionEndReason reason)
    {
        DeckleOrchestrationSource.Log.SessionEnded(entry.Id, ReasonName(reason));
        DeckleOrchestrationSource.Log.SessionEndedDetail(entry.Id, entry.DisplayName);
    }

    private static string ReasonName(SessionEndReason reason) => reason switch
    {
        SessionEndReason.Exited => "exited",
        SessionEndReason.EntryRemoved => "entry_removed",
        SessionEndReason.EntryDisabled => "entry_disabled",
        SessionEndReason.Shutdown => "shutdown",
        _ => "unknown",
    };
}
