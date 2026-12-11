namespace Deckle.Diagnostics;

internal static class OffWorkerReport
{
    private static readonly object Gate = new();
    private static Task _tail = Task.CompletedTask;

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
