using System.Runtime.InteropServices;

namespace Deckle.Input;

public sealed partial class KeyboardInputHost
{
    private const uint HeartbeatTimerId = 2;

    private const uint HeartbeatTimerMs = 30_000;

    private const int HookSilenceThreshold = 16;

    private const double RelayQuietMs = 30_000;

    private readonly RepeatingIncident _hookSilence = new(HookSilenceThreshold, quietMs: 0);
    private readonly RepeatingIncident _relayIncident = new(threshold: 1, RelayQuietMs);

    private int _hookQueueDrops;
    private int _timerFailures;
    private int _lastTimerError;

    private int _postFailures;
    private int _lastPostError;

    private void NotePostFailure()
    {
        Volatile.Write(ref _lastPostError, Marshal.GetLastWin32Error());
        Interlocked.Increment(ref _postFailures);
    }

    private void NoteTimerFailure()
    {
        _lastTimerError = Marshal.GetLastWin32Error();
        _timerFailures++;
    }

    private void NoteUnpairedRawWheel(double nowMs)
    {
        if (_hookSilence.Record(nowMs))
            DeckleInputSource.Log.MouseHookSilenceStarted("raw_wheel_without_hook", _hookSilence.Occurrences);
    }

    private void NoteHookWheelSeen(double nowMs)
    {
        if (_hookSilence.Clear(nowMs, out int unpaired))
            DeckleInputSource.Log.MouseHookSilenceEnded("hook_wheel_seen", unpaired);
    }

    private void EvaluateRelayHealth(double nowMs)
    {
        int drops = _hookQueueDrops;
        int timers = _timerFailures;
        int posts = Interlocked.Exchange(ref _postFailures, 0);
        _hookQueueDrops = 0;
        _timerFailures = 0;

        bool opened = false;
        string reason = "";
        int win32Error = 0;
        if (drops > 0)
        {
            opened |= _relayIncident.Record(nowMs, drops);
            reason = "queue_full";
            win32Error = 0;
        }
        if (timers > 0)
        {
            opened |= _relayIncident.Record(nowMs, timers);
            reason = "timer_failed";
            win32Error = _lastTimerError;
        }
        if (posts > 0)
        {
            opened |= _relayIncident.Record(nowMs, posts);
            reason = "post_failed";
            win32Error = Volatile.Read(ref _lastPostError);
        }

        if (opened)
            DeckleInputSource.Log.InputRelayDegraded(reason, win32Error, _relayIncident.Occurrences);
        else if (_relayIncident.Clear(nowMs, out int total))
            DeckleInputSource.Log.InputRelayRecovered("relay_quiet", total);
    }

    private void StartHeartbeat()
    {
        if (RawInputInterop.SetTimer(_hwnd, HeartbeatTimerId, HeartbeatTimerMs, IntPtr.Zero) == 0)
            NoteTimerFailure();
    }

    private void OnHeartbeat()
    {
        double nowMs = RawInputHost.NowMs;
        EvaluateRelayHealth(nowMs);
        if (HasRollupActivity && IsKeyboardRollupEnabled())
            TrackRollup(nowMs);
    }

    private void CloseHealthIncidents()
    {
        if (_hookSilence.Close(out int unpaired))
            DeckleInputSource.Log.MouseHookSilenceEnded("host_stopped", unpaired);

        _hookQueueDrops = 0;
        _timerFailures = 0;
        Interlocked.Exchange(ref _postFailures, 0);
        if (_relayIncident.Close(out int total))
            DeckleInputSource.Log.InputRelayRecovered("host_stopped", total);
    }
}
