namespace Deckle.Folders.Views;

internal sealed class FileMarkQueue
{
    private readonly object _gate = new();
    private Task _tail = Task.CompletedTask;

    public Task Run(Action work) => Run(() =>
    {
        work();
        return true;
    });

    public Task<T> Run<T>(Func<T> work)
    {
        lock (_gate)
        {
            Task<T> next = _tail.ContinueWith(_ => work(), CancellationToken.None,
                TaskContinuationOptions.None, TaskScheduler.Default);
            _tail = next;
            return next;
        }
    }
}
