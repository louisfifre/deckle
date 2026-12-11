namespace Deckle.Orchestration;

internal sealed class FailureIncident
{
    private int _open;

    public bool Open() => Interlocked.Exchange(ref _open, 1) == 0;

    public bool Close() => Interlocked.Exchange(ref _open, 0) == 1;
}