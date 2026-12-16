namespace Deckle.Orchestration;

public interface IForegroundMonitor
{
    event Action<ForegroundChange>? ForegroundChanged;

    ForegroundChange? Current { get; }
}
