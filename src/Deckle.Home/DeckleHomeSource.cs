using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Home;

[EventSource(Name = "Deckle-Home")]
public sealed class DeckleHomeSource : DeckleEventSource
{
    public static readonly DeckleHomeSource Log = new();

    private DeckleHomeSource() { }

    private const EventKeywords Gesture = (EventKeywords)0x400;

    public const int EvtGestureCompleted = 1;
    public const int EvtSchemaRejectedDetail = 3;
    public const int EvtSchemaUnavailable = 4;
    public const int EvtSchemaAttemptFailed = 5;
    public const int EvtSchemaReady = 6;
    public const int EvtGesturePartiallyApplied = 7;
    public const int EvtDeleteRefused = 8;
    public const int EvtObjectBinned = 9;

    [Event(EvtGestureCompleted,
           Level = EventLevel.Verbose,
           Keywords = Gesture,
           Message = "gesture={0} | duration_ms={1:F1}")]
    public void GestureCompleted(string gesture, double duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtGestureCompleted, gesture, duration_ms);
    }

    [Event(EvtSchemaUnavailable,
           Level = EventLevel.Warning,
           Keywords = Gesture,
           Message = "The Home schema could not be read, so Home actions wait until it can\nwork_id={0} | reason={1} | ex_type={2} | status_code={3}")]
    public void SchemaUnavailable(string work_id, string reason, string ex_type, int status_code)
    {
        if (IsEnabled()) WriteEvent(EvtSchemaUnavailable, work_id, reason, ex_type, status_code);
    }

    [Event(EvtSchemaAttemptFailed,
           Level = EventLevel.Verbose,
           Keywords = Gesture,
           Message = "work_id={0} | reason={1} | ex_type={2} | status_code={3} | failures={4}")]
    public void SchemaAttemptFailed(string work_id, string reason, string ex_type, int status_code, int failures)
    {
        if (IsEnabled()) WriteEvent(EvtSchemaAttemptFailed, work_id, reason, ex_type, status_code, failures);
    }

    [Event(EvtSchemaRejectedDetail,
           Level = EventLevel.Verbose,
           Keywords = Gesture,
           Message = "reason={0} | failed_checks={1}")]
    public void SchemaRejectedDetail(string reason, int failed_checks)
    {
        if (IsEnabled()) WriteEvent(EvtSchemaRejectedDetail, reason, failed_checks);
    }

    [Event(EvtGesturePartiallyApplied,
           Level = EventLevel.Warning,
           Keywords = Gesture,
           Message = "A Home batch was only partly applied, so some of its changes are missing\ngesture={0} | applied={1} | not_attempted={2} | ex_type={3}")]
    public void GesturePartiallyApplied(string gesture, int applied, int not_attempted, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtGesturePartiallyApplied, gesture, applied, not_attempted, ex_type);
    }

    [Event(EvtDeleteRefused,
           Level = EventLevel.Informational,
           Keywords = Gesture,
           Tags = ObservationTags.Milestone,
           Message = "A Home object was not moved to the bin")]
    public void DeleteRefused(string reason, string type_key)
    {
        if (IsEnabled()) WriteEvent(EvtDeleteRefused, reason, type_key);
    }

    [Event(EvtObjectBinned,
           Level = EventLevel.Informational,
           Keywords = Gesture,
           Tags = ObservationTags.Milestone,
           Message = "A Home object was moved to the bin")]
    public void ObjectBinned(string type_key)
    {
        if (IsEnabled()) WriteEvent(EvtObjectBinned, type_key);
    }

    [Event(EvtSchemaReady,
           Level = EventLevel.Informational,
           Keywords = Gesture,
           Tags = ObservationTags.Milestone,
           Message = "The Home schema is ready")]
    public void SchemaReady(string work_id, int after_failures, double elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtSchemaReady, work_id, after_failures, elapsed_ms);
    }
}
