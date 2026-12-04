namespace Deckle.Folders.Cli;

// Progress<T> posts to another thread; the progress lines must come in order
// and before the final document, so this one reports on the caller's thread.
internal sealed class SyncProgress(Action<int> report) : IProgress<int>
{
    public void Report(int value) => report(value);
}
