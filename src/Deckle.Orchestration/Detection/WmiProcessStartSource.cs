using System.Management;

namespace Deckle.Orchestration;

public sealed class WmiProcessStartSource : IProcessStartSource
{
    private const string Query = "SELECT * FROM Win32_ProcessStartTrace";

    private static int _unavailableReported;

    private static int _droppedReported;

    private readonly object _gate = new();
    private ManagementEventWatcher? _watcher;
    private bool _disposed;

    public event Action<ProcessStarted>? Started;

    public bool Start()
    {
        lock (_gate)
        {
            if (_disposed) return false;
            if (_watcher is not null) return true;

            var watcher = new ManagementEventWatcher(new WqlEventQuery(Query));
            watcher.EventArrived += OnEventArrived;
            try
            {
                watcher.Start();
            }
            catch (Exception ex)
            {
                watcher.EventArrived -= OnEventArrived;
                watcher.Dispose();
                LogUnavailable(ex, firstTime: Interlocked.Exchange(ref _unavailableReported, 1) == 0);
                return false;
            }

            watcher.Stopped += OnStopped;
            Volatile.Write(ref _watcher, watcher);
            DeckleOrchestrationSource.Log.ProcessTraceStarted();
            return true;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            ManagementEventWatcher? watcher = _watcher;
            Volatile.Write(ref _watcher, null);
            if (watcher is null) return;

            watcher.Stopped -= OnStopped;
            watcher.EventArrived -= OnEventArrived;
            try
            {
                watcher.Stop();
            }
            catch (Exception ex)
            {
                DeckleOrchestrationSource.Log.ProcessTraceStopFailed(ex.GetType().Name, ex.Message);
            }
            finally
            {
                watcher.Dispose();
            }
            DeckleOrchestrationSource.Log.ProcessTraceStopped();
        }
    }

    public void Dispose()
    {
        Stop();
        lock (_gate) _disposed = true;
    }

    private void OnEventArrived(object sender, EventArrivedEventArgs e)
    {
        ProcessStarted started;
        try
        {
            ManagementBaseObject data = e.NewEvent;
            int pid = (int)Convert.ToUInt32(data["ProcessID"]);
            string name = AppMatcher.NormalizeProcessName(data["ProcessName"] as string);
            string? path = ProcessNativeMethods.TryGetImagePath(pid);
            started = new ProcessStarted(pid, name, path);
        }
        catch (Exception ex)
        {
            LogDropped("read", ex);
            return;
        }

        try
        {
            Started?.Invoke(started);
        }
        catch (Exception ex)
        {
            LogDropped("deliver", ex);
        }
    }

    private void OnStopped(object sender, StoppedEventArgs e)
    {
        if (!ReferenceEquals(sender, Volatile.Read(ref _watcher))) return;
        DeckleOrchestrationSource.Log.ProcessTraceLost(e.Status.ToString());
    }

    private static void LogDropped(string stage, Exception ex)
    {
        if (Interlocked.Exchange(ref _droppedReported, 1) == 0)
        {
            DeckleOrchestrationSource.Log.ProcessTraceEventDropped(stage, ex.GetType().Name, ex.Message);
        }
        else
        {
            DeckleOrchestrationSource.Log.ProcessTraceEventDroppedDetail(stage, ex.GetType().Name, ex.Message);
        }
    }

    internal static void LogUnavailable(Exception ex, bool firstTime)
    {
        if (firstTime)
        {
            DeckleOrchestrationSource.Log.ProcessTraceUnavailable(
                Environment.IsPrivilegedProcess, ex.GetType().Name, ex.Message, ex.HResult);
        }
        else
        {
            DeckleOrchestrationSource.Log.ProcessTraceUnavailableDetail(ex.GetType().Name, ex.Message, ex.HResult);
        }
    }
}
