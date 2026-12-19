namespace Deckle.Orchestration;

public sealed class NullForegroundMonitor : IForegroundMonitor
{
    public event Action<ForegroundChange>? ForegroundChanged
    {
        add { }
        remove { }
    }

    public ForegroundChange? Current => null;
}
