using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-Diagnostics")]
public sealed class DeckleDiagnosticsSource : DeckleEventSource
{
    public static readonly DeckleDiagnosticsSource Log = new();

    private DeckleDiagnosticsSource() { }

    // Event ids are public in the ETW manifest; never reuse one, retired ids included
    public const int EvtSinkFaulted        = 1;
    public const int EvtSinkRecovered      = 2;
    public const int EvtBootReplayOverflow = 3;
    public const int EvtFlushFailed        = 4;
    public const int EvtFlushTimedOut      = 5;
    public const int EvtArchivesPruned     = 6;
    public const int EvtRotationFailed     = 7;
    public const int EvtRotationRecovered  = 8;
    public const int EvtRowUnrouted        = 9;
    public const int EvtRowsRoutedAgain    = 10;
    public const int EvtMessageTemplateBroken = 11;
    public const int EvtSettingsLoadWarning = 12;
    public const int EvtSettingsLoadError = 13;
    public const int EvtIncidentListenerFaulted = 14;
    public const int EvtIncidentListenerRecovered = 15;
    public const int EvtLinesLost = 16;

    [Event(EvtSinkFaulted,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A log sink failed to write, so its rows are lost until it writes again\nsink={0} | ex_type={1} | ex_message={2}")]
    public void SinkFaulted(string sink, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSinkFaulted, sink, ex_type, ex_message);
    }

    [Event(EvtSinkRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A log sink writes again")]
    public void SinkRecovered(string sink, int failed_writes)
    {
        if (IsEnabled()) WriteEvent(EvtSinkRecovered, sink, failed_writes);
    }

    [Event(EvtLinesLost,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A log sink lost lines while its disk did not write\nsink={0} | lost_lines={1}")]
    public void LinesLost(string sink, int lost_lines)
    {
        if (IsEnabled()) WriteEvent(EvtLinesLost, sink, lost_lines);
    }

    [Event(EvtBootReplayOverflow,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The boot replay buffer was full, so early events were dropped\ndropped={0} | capacity={1}")]
    public void BootReplayOverflow(int dropped, int capacity)
    {
        if (IsEnabled()) WriteEvent(EvtBootReplayOverflow, dropped, capacity);
    }

    [Event(EvtFlushFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A log sink could not flush, so its last rows may be missing from disk\nsink={0} | ex_type={1} | ex_message={2}")]
    public void FlushFailed(string sink, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtFlushFailed, sink, ex_type, ex_message);
    }

    [Event(EvtFlushTimedOut,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A log sink did not flush in time, so its last rows may be missing from disk\nsink={0} | timeout_ms={1}")]
    public void FlushTimedOut(string sink, int timeout_ms)
    {
        if (IsEnabled()) WriteEvent(EvtFlushTimedOut, sink, timeout_ms);
    }

    [Event(EvtArchivesPruned,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Old log archives were pruned")]
    public void ArchivesPruned(int pruned, string file_name, int kept)
    {
        if (IsEnabled()) WriteEvent(EvtArchivesPruned, pruned, file_name, kept);
    }

    [Event(EvtRotationFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A log file could not be rolled or pruned, so the log takes more disk than its cap\nfile_name={0} | step={1} | ex_type={2} | ex_message={3}")]
    public void RotationFailed(string file_name, string step, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtRotationFailed, file_name, step, ex_type, ex_message);
    }

    [Event(EvtRotationRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A log file rolls and prunes again")]
    public void RotationRecovered(string file_name, int failed_attempts)
    {
        if (IsEnabled()) WriteEvent(EvtRotationRecovered, file_name, failed_attempts);
    }

    [Event(EvtRowUnrouted,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A log sink had no file for a row and skipped it, so the dataset has a gap\nsink={0}")]
    public void RowUnrouted(string sink)
    {
        if (IsEnabled()) WriteEvent(EvtRowUnrouted, sink);
    }

    [Event(EvtRowsRoutedAgain,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A log sink routes rows again")]
    public void RowsRoutedAgain(string sink, int skipped_rows)
    {
        if (IsEnabled()) WriteEvent(EvtRowsRoutedAgain, sink, skipped_rows);
    }

    [Event(EvtMessageTemplateBroken,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An event's message template cannot be formatted\nevent_name={1} | provider={0} | ex_type={2}")]
    public void MessageTemplateBroken(string provider, string event_name, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtMessageTemplateBroken, provider, event_name, ex_type);
    }

    [Event(EvtSettingsLoadWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The logging and telemetry settings store worked around a problem\nmessage={0}")]
    public void SettingsLoadWarning(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadWarning, message);
    }

    [Event(EvtSettingsLoadError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The logging and telemetry settings could not be saved or applied\nmessage={0}")]
    public void SettingsLoadError(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadError, message);
    }

    [Event(EvtIncidentListenerFaulted,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A listener of the user incident registry failed, so the tray may not show the open incidents\nlistener={0} | ex_type={1} | ex_message={2}")]
    public void IncidentListenerFaulted(string listener, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtIncidentListenerFaulted, listener, ex_type, ex_message);
    }

    [Event(EvtIncidentListenerRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The user incident registry's listeners run again")]
    public void IncidentListenerRecovered(int failed_calls)
    {
        if (IsEnabled()) WriteEvent(EvtIncidentListenerRecovered, failed_calls);
    }
}
