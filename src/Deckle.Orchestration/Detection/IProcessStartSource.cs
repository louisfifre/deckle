namespace Deckle.Orchestration;

public interface IProcessStartSource : IDisposable
{
    event Action<ProcessStarted>? Started;

    bool Start();

    void Stop();
}
