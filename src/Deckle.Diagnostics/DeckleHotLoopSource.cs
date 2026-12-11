using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-HotLoop")]
public sealed class DeckleHotLoopSource : DeckleEventSource
{
    public static readonly DeckleHotLoopSource Log = new();

    private DeckleHotLoopSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtLoopStalled   = 2;
    public const int EvtLoopRecovered = 3;

    [Event(EvtLoopStalled,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Tags = ObservationTags.Milestone,
           Message = "A loop that should be running stopped ticking\nloop={0} | window_s={1} | total={2}")]
    public void LoopStalled(string loop, int window_s, long total)
    {
        if (!IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtLoopStalled, loop, window_s, total);
    }

    [Event(EvtLoopRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Tags = ObservationTags.Milestone,
           Message = "A stalled loop is settled")]
    public void LoopRecovered(string loop, string reason, int stalled_s)
    {
        if (!IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtLoopRecovered, loop, reason, stalled_s);
    }
}
