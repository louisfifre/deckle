using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Mail.Hub;

[EventSource(Name = "Deckle-MailHub")]
public sealed class DeckleMailHubSource : DeckleEventSource
{
    public static readonly DeckleMailHubSource Log = new();

    private DeckleMailHubSource() { }

    // Event ids are public in the ETW manifest: never reuse one after deleting an event.
    public const int EvtDataLoaded = 1;
    public const int EvtNavigationFailed = 2;
    public const int EvtPageShown = 3;
    public const int EvtGestureApplied = 4;

    [Event(EvtDataLoaded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The Mail window loaded its data")]
    public void DataLoaded(string source, int mailboxes, int waiting, int lines)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtDataLoaded, source, mailboxes, waiting, lines);
    }

    [Event(EvtNavigationFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Opening a page of the Mail window failed\npage={0} | ex_type={1} | ex_message={2}")]
    public void NavigationFailed(string page, string ex_type, string ex_message)
    {
        if (IsEnabled(EventLevel.Error, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtNavigationFailed, page, ex_type, ex_message);
    }

    [Event(EvtPageShown,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "page={0} | duration_ms={1}")]
    public void PageShown(string page, long duration_ms)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtPageShown, page, duration_ms);
    }

    [Event(EvtGestureApplied,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "gesture={0} | applied={1}")]
    public void GestureApplied(string gesture, bool applied)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtGestureApplied, gesture, applied);
    }
}
