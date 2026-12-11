using static Deckle.Shell.Foreground.ForegroundNativeMethods;

namespace Deckle.Shell.Foreground;

// WinEvent hooks deliver on the thread that called Start, which must pump messages; UnhookWinEvent fails from any other thread.
public sealed partial class ForegroundWatcher : IDisposable
{
    private IntPtr _foregroundHook;
    private IntPtr _locationHook;
    private uint _locationHookProcessId;
    private bool _locationFailureReported;
    private bool _started;

    private WinEventProc? _foregroundProc;
    private WinEventProc? _locationProc;

    private ForegroundState _current = ForegroundState.None;

    public ForegroundState Current => Volatile.Read(ref _current);

    public event Action<ForegroundState>? Changed;

    public bool Start()
    {
        if (_started) return true;

        _foregroundProc = OnForegroundEvent;
        _foregroundHook = SetWinEventHook(
            EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero, _foregroundProc, 0, 0, WINEVENT_OUTOFCONTEXT);
        if (_foregroundHook == IntPtr.Zero)
        {
            int error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
            _foregroundProc = null;
            DeckleShellForegroundSource.Log.WatcherStartFailed("foreground_hook_failed", error);
            return false;
        }

        _started = true;
        _locationProc = OnLocationChange;
        DeckleShellForegroundSource.Log.WatcherStarted();

        var state = ProbeWindow(Deckle.Core.NativeMethods.GetForegroundWindow());
        ArmLocationHook(state.ProcessId);
        Publish(state, "start");
        return true;
    }

    public void Stop()
    {
        if (!_started) return;
        _started = false;

        DisarmLocationHook();
        UnhookWinEvent(_foregroundHook);
        _foregroundHook = IntPtr.Zero;
        _foregroundProc = null;
        _locationProc = null;
        _locationFailureReported = false;

        Volatile.Write(ref _current, ForegroundState.None);
        DeckleShellForegroundSource.Log.WatcherStopped();
    }

    public void Dispose() => Stop();

    private void OnForegroundEvent(
        IntPtr hWinEventHook, uint evt, IntPtr hwnd,
        int idObject, int idChild, uint idEventThread, uint dwmsEventTime)
    {
        if (!_started || idObject != OBJID_WINDOW) return;

        IntPtr foreground = Deckle.Core.NativeMethods.GetForegroundWindow();
        if (foreground != IntPtr.Zero) hwnd = foreground;
        if (hwnd == _current.Hwnd) return;

        var state = ProbeWindow(hwnd);
        if (state.ProcessId != _locationHookProcessId)
        {
            DisarmLocationHook();
            ArmLocationHook(state.ProcessId);
        }
        Publish(state, "foreground");
    }

    private void OnLocationChange(
        IntPtr hWinEventHook, uint evt, IntPtr hwnd,
        int idObject, int idChild, uint idEventThread, uint dwmsEventTime)
    {
        if (!_started) return;
        var current = _current;
        if (hwnd != current.Hwnd || hwnd == IntPtr.Zero
            || idObject != OBJID_WINDOW || idChild != 0) return;

        var placed = ProbePlacement(current);
        if (placed == current) return;
        Publish(placed, "location");
    }

    private void ArmLocationHook(uint processId)
    {
        if (processId == 0 || _locationProc is null) return;

        _locationHook = SetWinEventHook(
            EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE,
            IntPtr.Zero, _locationProc, processId, 0, WINEVENT_OUTOFCONTEXT);
        if (_locationHook != IntPtr.Zero)
        {
            _locationHookProcessId = processId;
            if (_locationFailureReported)
            {
                _locationFailureReported = false;
                DeckleShellForegroundSource.Log.HookRecovered("location");
            }
            return;
        }

        int error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
        if (!_locationFailureReported)
        {
            DeckleShellForegroundSource.Log.HookFailed("location", error);
            _locationFailureReported = true;
        }
        DeckleShellForegroundSource.Log.HookFailedDetail("location", processId, error);
    }

    private void DisarmLocationHook()
    {
        if (_locationHook != IntPtr.Zero) UnhookWinEvent(_locationHook);
        _locationHook = IntPtr.Zero;
        _locationHookProcessId = 0;
    }

    private void Publish(ForegroundState state, string reason)
    {
        var previous = _current;
        Volatile.Write(ref _current, state);

        if (reason != "location" || state.Fullscreen != previous.Fullscreen)
        {
            DeckleShellForegroundSource.Log.ForegroundChanged(
                state.ProcessName, StageName(state.Fullscreen), reason);
        }

        Changed?.Invoke(state);
    }

    private static string StageName(FullscreenStage stage) => stage switch
    {
        FullscreenStage.NotificationState => "notification_state",
        FullscreenStage.Geometry          => "geometry",
        _                                 => "none",
    };
}
