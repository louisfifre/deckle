namespace Deckle.Diagnostics;

public interface ILogSink
{
    bool Wants(EventEntry entry);

    void Write(EventEntry entry);
}
