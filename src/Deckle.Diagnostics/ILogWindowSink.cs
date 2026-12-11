namespace Deckle.Diagnostics;

public interface ILogWindowSink
{
    void Write(EventEntry entry);
}
