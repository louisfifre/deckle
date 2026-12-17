using System.Runtime.InteropServices;
using Deckle.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace Deckle.Orchestration;

public sealed class ProcessExitWatch : IDisposable
{
    private const int ERROR_INVALID_PARAMETER = 87;

    private static int _unavailableReported;

    private readonly FailureIncident _callbackIncident = new();

    private readonly object _gate = new();
    private readonly Dictionary<int, Registration> _watches = new();
    private bool _disposed;

    public bool Watch(int pid, Action<int> onExited)
    {
        ArgumentNullException.ThrowIfNull(onExited);

        lock (_gate)
        {
            if (_disposed) return false;
            if (_watches.ContainsKey(pid)) return true;

            nint raw = ProcessNativeMethods.OpenProcess(ProcessNativeMethods.SYNCHRONIZE, false, pid);
            if (raw != 0)
            {
                var handle = new ProcessWaitHandle(new SafeWaitHandle(raw, ownsHandle: true));
                RegisteredWaitHandle registration = ThreadPool.RegisterWaitForSingleObject(
                    handle,
                    (_, _) => OnSignaled(pid, onExited),
                    state: null,
                    Timeout.Infinite,
                    executeOnlyOnce: true);
                _watches[pid] = new Registration(handle, registration);
                return true;
            }

            int error = Marshal.GetLastPInvokeError();
            if (error != ERROR_INVALID_PARAMETER)
            {
                LogUnavailable(pid, error, firstTime: Interlocked.Exchange(ref _unavailableReported, 1) == 0);
                return false;
            }
        }

        // OpenProcess fails with ERROR_INVALID_PARAMETER when no process has that id any more.
        NotifyExited(pid, onExited);
        return true;
    }

    public void Unwatch(int pid)
    {
        Registration? removed;
        lock (_gate)
        {
            if (!_watches.Remove(pid, out removed)) return;
        }
        removed.Release();
    }

    public void UnwatchAll()
    {
        List<Registration> removed;
        lock (_gate)
        {
            removed = [.. _watches.Values];
            _watches.Clear();
        }
        foreach (Registration registration in removed) registration.Release();
    }

    public void Dispose()
    {
        lock (_gate) _disposed = true;
        UnwatchAll();
    }

    private void OnSignaled(int pid, Action<int> onExited)
    {
        Registration? removed;
        lock (_gate)
        {
            if (!_watches.Remove(pid, out removed)) return;
        }
        removed.Release();
        NotifyExited(pid, onExited);
    }

    private void NotifyExited(int pid, Action<int> onExited)
    {
        try
        {
            onExited(pid);
            if (_callbackIncident.Close()) DeckleOrchestrationSource.Log.ExitWatchCallbackRecovered();
        }
        catch (Exception ex)
        {
            if (_callbackIncident.Open())
                DeckleOrchestrationSource.Log.ExitWatchCallbackFailed(pid, ExceptionTypeName.Of(ex), ex.Message);
            else
                DeckleOrchestrationSource.Log.ExitWatchCallbackFailedDetail(pid, ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    internal static void LogUnavailable(int pid, int win32Error, bool firstTime)
    {
        if (firstTime) DeckleOrchestrationSource.Log.ExitWatchUnavailable(pid, win32Error);
        else DeckleOrchestrationSource.Log.ExitWatchUnavailableDetail(pid, win32Error);
    }

    private sealed class Registration(ProcessWaitHandle handle, RegisteredWaitHandle wait)
    {
        public void Release()
        {
            wait.Unregister(null);
            handle.Dispose();
        }
    }

    private sealed class ProcessWaitHandle : WaitHandle
    {
        public ProcessWaitHandle(SafeWaitHandle handle) => SafeWaitHandle = handle;
    }
}
