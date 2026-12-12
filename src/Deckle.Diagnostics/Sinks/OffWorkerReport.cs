namespace Deckle.Diagnostics;

// Where a sink's own report leaves its worker.
//
// Emitting on the worker would dispatch back into the sink's bounded queue;
// with the queue full the worker would wait on itself. A pool thread breaks
// that cycle. The catch is there because nothing awaits the task: an exception
// left in it would surface later as an unobserved task fault and be reported as
// a crash, for a line that only failed to be written.
//
// The reports run one after the other, in the order they were asked for: an
// incident's closing line must never reach the log before its opening one,
// which two independent pool tasks allowed (JsonlSinkBugNotes.md).
internal static class OffWorkerReport
{
    private static readonly object Gate = new();
    private static Task _tail = Task.CompletedTask;

    // onWorker is false while a constructor runs: no worker exists yet, so the
    // report can be written in place.
    public static void Run(bool onWorker, Action report)
    {
        if (!onWorker)
        {
            report();
            return;
        }

        lock (Gate)
        {
            _tail = _tail.ContinueWith(
                _ =>
                {
                    try { report(); }
                    catch { }
                },
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default);
        }
    }
}
