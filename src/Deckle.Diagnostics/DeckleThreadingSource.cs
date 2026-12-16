using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-Threading")]
public sealed class DeckleThreadingSource : DeckleEventSource
{
    public static readonly DeckleThreadingSource Log = new();

    private DeckleThreadingSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtMarshalQueued                      = 1;
    public const int EvtMarshalCompleted                   = 2;
    public const int EvtDispatcherEnqueueRejected          = 4;
    public const int EvtDispatcherEnqueueRejectedDetail    = 6;
    public const int EvtMarshalStalled                     = 7;
    public const int EvtMarshalStallRepeated               = 8;
    public const int EvtMarshalStallRecovered              = 9;

    [Event(EvtMarshalQueued,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Threading,
           Message = "operation={0} | caller={1} | queue_depth={2}")]
    public void MarshalQueued(string operation, string caller, int queue_depth)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Threading)) return;
        WriteEvent(EvtMarshalQueued, operation, caller, queue_depth);
    }

    [Event(EvtMarshalCompleted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Threading,
           Message = "operation={0} | caller={1} | wait_ms={2} | run_ms={3}")]
    public void MarshalCompleted(string operation, string caller, int wait_ms, int run_ms)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Threading)) return;
        WriteEvent(EvtMarshalCompleted, operation, caller, wait_ms, run_ms);
    }

    [Event(EvtMarshalStalled,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Threading,
           Message = "The UI thread was blocked, so Deckle's windows stopped responding for a while\noperation={0} | caller={1} | waited_ms={2} | threshold_ms={3}")]
    public void MarshalStalled(string operation, string caller, int waited_ms, int threshold_ms)
    {
        if (!IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Threading)) return;
        WriteEvent(EvtMarshalStalled, operation, caller, waited_ms, threshold_ms);
    }

    [Event(EvtMarshalStallRepeated,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Threading,
           Message = "operation={0} | caller={1} | waited_ms={2} | stalls={3}")]
    public void MarshalStallRepeated(string operation, string caller, int waited_ms, int stalls)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Threading)) return;
        WriteEvent(EvtMarshalStallRepeated, operation, caller, waited_ms, stalls);
    }

    [Event(EvtMarshalStallRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Threading,
           Tags = ObservationTags.Milestone,
           Message = "The UI thread is responsive again")]
    public void MarshalStallRecovered(long stalls, long worst_wait_ms, long duration_ms)
    {
        if (!IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Threading)) return;
        WriteEvent(EvtMarshalStallRecovered, stalls, worst_wait_ms, duration_ms);
    }

    [Event(EvtDispatcherEnqueueRejected,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Threading,
           Message = "Work for the UI thread was refused because its queue has shut down, so it did not run")]
    public void DispatcherEnqueueRejected()
    {
        if (!IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Threading)) return;
        WriteEvent(EvtDispatcherEnqueueRejected);
    }

    [Event(EvtDispatcherEnqueueRejectedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Threading,
           Message = "caller_source={0} | reason={1}")]
    public void DispatcherEnqueueRejectedDetail(string caller_source, string reason)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Threading)) return;
        WriteEvent(EvtDispatcherEnqueueRejectedDetail, caller_source, reason);
    }
}

public sealed class MarshalStallWatch
{
    public static readonly MarshalStallWatch Shared = new();

    public const int StallThresholdMs = 1000;

    private readonly object _gate = new();
    private volatile bool _open;
    private int _stalls;
    private int _worstWaitMs;
    private long _openedAtMs;

    public void Observe(string operation, string caller, int wait_ms)
        => Observe(operation, caller, wait_ms, Environment.TickCount64);

    internal void Observe(string operation, string caller, int wait_ms, long nowMs)
    {
        bool late = wait_ms >= StallThresholdMs;
        if (!late && !_open) return;

        lock (_gate)
        {
            if (late)
            {
                _stalls++;
                if (wait_ms > _worstWaitMs) _worstWaitMs = wait_ms;
                if (!_open)
                {
                    _open = true;
                    _openedAtMs = nowMs;
                    DeckleThreadingSource.Log.MarshalStalled(operation, caller, wait_ms, StallThresholdMs);
                }
                else
                {
                    DeckleThreadingSource.Log.MarshalStallRepeated(operation, caller, wait_ms, _stalls);
                }
                return;
            }

            if (!_open) return;
            DeckleThreadingSource.Log.MarshalStallRecovered(_stalls, _worstWaitMs, nowMs - _openedAtMs);
            _open = false;
            _stalls = 0;
            _worstWaitMs = 0;
        }
    }
}
