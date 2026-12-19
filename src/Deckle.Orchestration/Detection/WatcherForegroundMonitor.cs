using Deckle.Diagnostics;
using Deckle.Shell.Foreground;

namespace Deckle.Orchestration;

public sealed class WatcherForegroundMonitor : IForegroundMonitor, IDisposable
{
    private const int MaxRememberedDeniedPids = 256;

    private readonly ForegroundWatcher _watcher;

    private readonly HashSet<int> _deniedPidsLogged = [];

    private readonly FailureIncident _deliveryIncident = new();

    private ForegroundChange? _current;
    private bool _disposed;

    public WatcherForegroundMonitor(ForegroundWatcher watcher)
    {
        ArgumentNullException.ThrowIfNull(watcher);
        _watcher = watcher;
        _watcher.Changed += OnWatcherChanged;
    }

    public event Action<ForegroundChange>? ForegroundChanged;

    public ForegroundChange? Current => Volatile.Read(ref _current);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _watcher.Changed -= OnWatcherChanged;
    }

    private void OnWatcherChanged(ForegroundState state)
    {
        if (_disposed) return;

        ForegroundChange? previous = Volatile.Read(ref _current);
        if (!ForegroundChangeMapping.IsNews(previous, state)) return;

        string? path = ProcessNativeMethods.TryGetImagePath((int)state.ProcessId);
        if (path is null) ReportPathUnavailable(state);

        ForegroundChange change = ForegroundChangeMapping.ToChange(state, path);
        Volatile.Write(ref _current, change);
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                ForegroundChanged?.Invoke(change);
                if (_deliveryIncident.Close()) DeckleOrchestrationSource.Log.ForegroundDeliveryRecovered();
            }
            catch (Exception ex)
            {
                LogDeliveryFailed(_deliveryIncident, change.ProcessId, ex);
            }
        });
    }

    internal static void LogDeliveryFailed(FailureIncident incident, int pid, Exception ex)
    {
        if (incident.Open())
            DeckleOrchestrationSource.Log.ForegroundDeliveryFailed(pid, ExceptionTypeName.Of(ex), ex.Message);
        else
            DeckleOrchestrationSource.Log.ForegroundDeliveryFailedDetail(pid, ExceptionTypeName.Of(ex), ex.Message);
    }

    private void ReportPathUnavailable(ForegroundState state)
    {
        int pid = (int)state.ProcessId;
        if (_deniedPidsLogged.Contains(pid)) return;
        if (_deniedPidsLogged.Count >= MaxRememberedDeniedPids) _deniedPidsLogged.Clear();
        _deniedPidsLogged.Add(pid);
        DeckleOrchestrationSource.Log.ForegroundPathUnavailable(pid, state.ProcessName);
    }
}
