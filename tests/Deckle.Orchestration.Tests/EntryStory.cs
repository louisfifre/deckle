using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Orchestration.Tests;

// What the log keeps of one entry, in the order it was written: the events
// that travel in the log and whose first payload is the entry's id.
//
// The provider is process-wide, and other classes of this assembly write on it
// in parallel. Some of their milestones carry no payload at all
// (ExitWatchCallbackRecovered): reading the first payload of such an event
// throws, so an event without one is never the entry's.
internal static class EntryStory
{
    public static EventWrittenEventArgs[] Of(IEnumerable<EventWrittenEventArgs> events, AppEntry entry)
        => events
            .Where(e => e.Level <= EventLevel.Warning || (e.Tags & ObservationTags.Milestone) != 0)
            .Where(e => e.Payload is { Count: > 0 } payload && Equals(payload[0], entry.Id))
            .ToArray();
}
