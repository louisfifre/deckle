using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-Resource")]
public sealed class DeckleResourceSource : DeckleEventSource
{
    public static readonly DeckleResourceSource Log = new();

    private DeckleResourceSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtResourceAcquired        = 1;
    public const int EvtResourceReleased        = 2;

    [Event(EvtResourceAcquired,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Resource,
           Message = "kind={0} | handle=0x{1:X} | size_bytes={2} | owner={3}")]
    public void ResourceAcquired(string kind, long handle, int size_bytes, string owner)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Resource)) return;
        WriteEvent(EvtResourceAcquired, kind, handle, size_bytes, owner);
    }

    [Event(EvtResourceReleased,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Resource,
           Message = "kind={0} | handle=0x{1:X} | age_ms={2} | owner={3}")]
    public void ResourceReleased(string kind, long handle, int age_ms, string owner)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Resource)) return;
        WriteEvent(EvtResourceReleased, kind, handle, age_ms, owner);
    }

}
