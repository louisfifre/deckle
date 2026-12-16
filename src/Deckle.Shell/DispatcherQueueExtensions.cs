using System.Diagnostics;
using System.Diagnostics.Tracing;
using Deckle.Diagnostics;
using Microsoft.UI.Dispatching;

namespace Deckle.Shell;

public static class DispatcherQueueExtensions
{
    [System.ThreadStatic]
    private static bool _logging;

    [System.ThreadStatic]
    private static bool _emittingMarshal;

    public static bool TryEnqueueOrLog(
        this DispatcherQueue queue,
        DispatcherQueueHandler callback,
        string source,
        string what,
        DispatcherQueuePriority priority = DispatcherQueuePriority.Normal)
    {
        bool ok = queue.TryEnqueue(priority, callback);
        if (!ok && !_logging)
        {
            _logging = true;
            try
            {
                DeckleThreadingSource.Log.DispatcherEnqueueRejected();
                DeckleThreadingSource.Log.DispatcherEnqueueRejectedDetail(source, what);
            }
            finally { _logging = false; }
        }
        return ok;
    }

    public static bool TryEnqueueObserved(
        this DispatcherQueue queue,
        string operation,
        string caller,
        DispatcherQueueHandler callback,
        string rejectSource,
        string rejectWhat,
        DispatcherQueuePriority priority = DispatcherQueuePriority.Normal)
    {
        bool verboseEnabled = OperationalLogAdmission.IsDetailEnabled(
            OperationalLogActivity.Windowing,
            DeckleThreadingSource.Log,
            EventLevel.Verbose,
            (EventKeywords)Keywords.Threading);

        if (!verboseEnabled || _emittingMarshal)
        {
            return queue.TryEnqueueOrLog(callback, rejectSource, rejectWhat, priority);
        }

        _emittingMarshal = true;
        try
        {
            var sw = Stopwatch.StartNew();
            DeckleThreadingSource.Log.MarshalQueued(operation, caller, queue_depth: -1);

            bool ok = queue.TryEnqueue(priority, () =>
            {
                int wait_ms = (int)sw.ElapsedMilliseconds;
                sw.Restart();
                try
                {
                    callback();
                }
                finally
                {
                    int run_ms = (int)sw.ElapsedMilliseconds;
                    DeckleThreadingSource.Log.MarshalCompleted(
                        operation, caller, wait_ms, run_ms);
                    if (priority != DispatcherQueuePriority.Low)
                    {
                        MarshalStallWatch.Shared.Observe(operation, caller, wait_ms);
                    }
                }
            });

            if (!ok && !_logging)
            {
                _logging = true;
                try
                {
                    DeckleThreadingSource.Log.DispatcherEnqueueRejected();
                    DeckleThreadingSource.Log.DispatcherEnqueueRejectedDetail(
                        rejectSource, rejectWhat);
                }
                finally { _logging = false; }
            }
            return ok;
        }
        finally { _emittingMarshal = false; }
    }
}
