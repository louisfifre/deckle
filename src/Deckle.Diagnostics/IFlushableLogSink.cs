namespace Deckle.Diagnostics;

public interface IFlushableLogSink : ILogSink, IDisposable
{
    void Flush();

    bool TryFlush(TimeSpan timeout);
}
