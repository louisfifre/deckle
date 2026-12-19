namespace Deckle.Shell.Taskbar;

internal sealed class InjectionBreaker(TimeProvider time)
{
    public static readonly TimeSpan QuickLoss = TimeSpan.FromSeconds(20);
    public const int MaxQuickLosses = 3;

    private readonly object _gate = new();
    private long _injectedAt;
    private bool _injected;
    private int _quickLosses;
    private bool _open;

    public bool IsOpen
    {
        get { lock (_gate) return _open; }
    }

    public void Injected()
    {
        lock (_gate)
        {
            _injectedAt = time.GetTimestamp();
            _injected = true;
        }
    }

    public bool Lost()
    {
        lock (_gate)
        {
            if (_open || !_injected) return false;
            _injected = false;

            if (time.GetElapsedTime(_injectedAt) > QuickLoss)
            {
                _quickLosses = 0;
                return false;
            }

            if (++_quickLosses < MaxQuickLosses) return false;
            _open = true;
            return true;
        }
    }
}
