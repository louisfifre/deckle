using System.Collections.Concurrent;

namespace Deckle.Folders;

// Shell icon and thumbnail calls need an STA thread and must not run on a UI thread (IShellItemImageFactory::GetImage)
public sealed class ShellWorkQueue : IDisposable
{
    private readonly BlockingCollection<Action> _jobs = [];
    private readonly Thread _thread;

    public ShellWorkQueue(string name)
    {
        _thread = new Thread(Run) { IsBackground = true, Name = name };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public Task<T> RunAsync<T>(Func<T> work, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested) return Task.FromCanceled<T>(cancellation);

        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            _jobs.Add(() =>
            {
                if (cancellation.IsCancellationRequested || _jobs.IsAddingCompleted)
                {
                    done.TrySetCanceled(cancellation.IsCancellationRequested ? cancellation : new CancellationToken(canceled: true));
                    return;
                }
                try { done.TrySetResult(work()); }
                catch (Exception ex) { done.TrySetException(ex); }
            });
        }
        catch (InvalidOperationException)
        {
            return Task.FromCanceled<T>(new CancellationToken(canceled: true));
        }
        return done.Task.WaitAsync(cancellation);
    }

    private void Run()
    {
        foreach (Action job in _jobs.GetConsumingEnumerable()) job();
    }

    public void Dispose() => _jobs.CompleteAdding();
}
