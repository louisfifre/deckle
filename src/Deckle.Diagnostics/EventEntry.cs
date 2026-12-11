using System.Collections.Generic;
using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

public sealed class EventEntry
{
    public System.DateTimeOffset Timestamp { get; }
    public string Provider { get; }
    public string EventName { get; }
    public EventLevel Level { get; }
    public EventKeywords Keywords { get; }
    public ObservationKind Kind { get; }
    public bool Milestone { get; }
    public bool Summary { get; }
    public bool MessageShowsValues { get; }
    public string? FormattedMessage { get; }
    public IReadOnlyDictionary<string, object?> Payload { get; }

    public EventEntry(
        System.DateTimeOffset timestamp,
        string provider,
        string eventName,
        EventLevel level,
        EventKeywords keywords,
        ObservationKind kind,
        string? formattedMessage,
        IReadOnlyDictionary<string, object?> payload,
        bool milestone = false,
        bool summary = false,
        bool messageShowsValues = false)
    {
        MessageShowsValues = messageShowsValues;
        Timestamp = timestamp;
        Provider = provider;
        EventName = eventName;
        Level = level;
        Keywords = keywords;
        Kind = kind;
        Milestone = milestone;
        Summary = summary;
        FormattedMessage = formattedMessage;
        Payload = payload;
    }
}
