using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Orchestration.Tests;

internal static class EntryStory
{
    public static EventWrittenEventArgs[] Of(IEnumerable<EventWrittenEventArgs> events, AppEntry entry)
        => events
            .Where(e => e.Level <= EventLevel.Warning || (e.Tags & ObservationTags.Milestone) != 0)
            .Where(e => e.Payload is { Count: > 0 } payload && Equals(payload[0], entry.Id))
            .ToArray();
}
