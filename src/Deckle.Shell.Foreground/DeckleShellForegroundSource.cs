using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Shell.Foreground;

[EventSource(Name = "Deckle-Foreground")]
public sealed class DeckleShellForegroundSource : DeckleEventSource
{
    public static readonly DeckleShellForegroundSource Log = new();

    private DeckleShellForegroundSource() { }

    private bool IsWindowingDetailEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsDetailEnabled(
            OperationalLogActivity.Windowing, this, level, keywords);

    public const int EvtWatcherStarted     = 1;
    public const int EvtWatcherStopped     = 2;
    public const int EvtForegroundChanged  = 5;
    public const int EvtHookFailed         = 6;
    public const int EvtHookFailedDetail   = 7;
    public const int EvtHookRecovered      = 8;
    public const int EvtWatcherStartFailed = 9;

    [Event(EvtWatcherStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Watcher started")]
    public void WatcherStarted()
    {
        if (IsEnabled()) WriteEvent(EvtWatcherStarted);
    }

    [Event(EvtWatcherStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The foreground watcher failed to start, so fullscreen detection is off\nreason={0} | win32_error={1}")]
    public void WatcherStartFailed(string reason, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtWatcherStartFailed, reason, win32_error);
    }

    [Event(EvtWatcherStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Watcher stopped")]
    public void WatcherStopped()
    {
        if (IsEnabled()) WriteEvent(EvtWatcherStopped);
    }

    [Event(EvtHookFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A foreground hook failed — fullscreen detection is degraded\nhook={0} | win32_error={1}")]
    public void HookFailed(string hook, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtHookFailed, hook, win32_error);
    }

    [Event(EvtHookFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "hook={0} | process_id={1} | win32_error={2}")]
    public void HookFailedDetail(string hook, long process_id, int win32_error)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtHookFailedDetail, hook, process_id, win32_error);
    }

    [Event(EvtHookRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Foreground hook armed again, fullscreen detection is back")]
    public void HookRecovered(string hook)
    {
        if (IsEnabled()) WriteEvent(EvtHookRecovered, hook);
    }

    [Event(EvtForegroundChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "process_name={0} | fullscreen={1} | reason={2}")]
    public void ForegroundChanged(string process_name, string fullscreen, string reason)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Windowing)) return;
        WriteEvent(EvtForegroundChanged, process_name, fullscreen, reason);
    }
}
