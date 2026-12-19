using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Input.PrecisionScroll;

[EventSource(Name = "Deckle-PrecisionScroll")]
public sealed class DecklePrecisionScrollSource : DeckleEventSource
{
    public static readonly DecklePrecisionScrollSource Log = new();

    private DecklePrecisionScrollSource() { }

    public const int EvtEngineStoppedDetail = 3;
    public const int EvtEngineStarted = 11;
    public const int EvtEngineStartedDetail = 12;
    public const int EvtEngineStopped = 13;
    public const int EvtUnavailable = 14;
    public const int EvtTouchpadSettingsUnavailable = 15;
    public const int EvtInjectionFailed = 16;
    public const int EvtWorkerFaulted = 17;
    public const int EvtQueueOverloaded = 18;
    public const int EvtInactive = 19;
    public const int EvtStopSlow = 20;
    public const int EvtSettingsLoadWarning = 21;
    public const int EvtSettingsLoadError = 22;
    public const int EvtRestartScheduledDetail = 23;
    public const int EvtFellBackToNativeWheel = 24;
    public const int EvtFallbackRecovered = 25;

    [Event(EvtEngineStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Precision scrolling enabled")]
    public void EngineStarted(bool direction_reversed, bool mouse_hook)
    {
        if (IsEnabled()) WriteEvent(EvtEngineStarted, direction_reversed, mouse_hook);
    }

    [Event(EvtEngineStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "distance_per_detent_mm={0} | initial_step_duration_ms={1} | quiet_period_scale={2} | queue_capacity={3}")]
    public void EngineStartedDetail(
        double distance_per_detent_mm,
        double initial_step_duration_ms,
        double quiet_period_scale,
        int queue_capacity)
    {
        if (IsEnabled())
            WriteEvent(EvtEngineStartedDetail,
                distance_per_detent_mm, initial_step_duration_ms, quiet_period_scale, queue_capacity);
    }

    [Event(EvtEngineStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Precision scrolling disabled")]
    public void EngineStopped(string outcome, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtEngineStopped, outcome, reason);
    }

    [Event(EvtEngineStoppedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "detents={0} | gestures={1} | rollovers={2}")]
    public void EngineStoppedDetail(long detents, long gestures, long rollovers)
    {
        if (IsEnabled()) WriteEvent(EvtEngineStoppedDetail, detents, gestures, rollovers);
    }

    [Event(EvtUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Precision scrolling could not start, so the wheel scrolls natively\nreason={0} | win32_error={1} | ex_type={2} | ex_message={3}")]
    public void Unavailable(string reason, int win32_error, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtUnavailable, reason, win32_error, ex_type, ex_message);
    }

    [Event(EvtTouchpadSettingsUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The touchpad scroll direction could not be read, so precision scrolling did not start\nwin32_error={0}")]
    public void TouchpadSettingsUnavailable(int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtTouchpadSettingsUnavailable, win32_error);
    }

    [Event(EvtInjectionFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Windows refused a touchpad frame, so precision scrolling stopped and the wheel scrolls natively\naction={0} | win32_error={1}")]
    public void InjectionFailed(string action, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtInjectionFailed, action, win32_error);
    }

    [Event(EvtWorkerFaulted,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Precision scrolling stopped on an unexpected error, so the wheel scrolls natively\nex_type={0} | ex_message={1}")]
    public void WorkerFaulted(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtWorkerFaulted, ex_type, ex_message);
    }

    [Event(EvtQueueOverloaded,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Precision scrolling stopped to protect input latency, so the wheel scrolls natively\nreason={0} | queue_capacity={1}")]
    public void QueueOverloaded(string reason, int queue_capacity)
    {
        if (IsEnabled()) WriteEvent(EvtQueueOverloaded, reason, queue_capacity);
    }

    [Event(EvtInactive,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Precision scrolling cannot intercept the wheel, so the wheel scrolls natively\nreason={0}")]
    public void Inactive(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtInactive, reason);
    }

    [Event(EvtStopSlow,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Precision scrolling is slow to stop\ntimeout_ms={0}")]
    public void StopSlow(int timeout_ms)
    {
        if (IsEnabled()) WriteEvent(EvtStopSlow, timeout_ms);
    }

    [Event(EvtRestartScheduledDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "reason={0} | delay_ms={1}")]
    public void RestartScheduledDetail(string reason, long delay_ms)
    {
        if (IsEnabled()) WriteEvent(EvtRestartScheduledDetail, reason, delay_ms);
    }

    [Event(EvtFellBackToNativeWheel,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Precision scrolling stopped again after its restart, so the wheel scrolls natively until the switch is turned off and on\nreason={0}")]
    public void FellBackToNativeWheel(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtFellBackToNativeWheel, reason);
    }

    [Event(EvtFallbackRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Precision scrolling no longer stays off, the person toggled it")]
    public void FallbackRecovered(string previous_reason)
    {
        if (IsEnabled()) WriteEvent(EvtFallbackRecovered, previous_reason);
    }

    [Event(EvtSettingsLoadWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The precision scrolling settings store worked around a problem\nmessage={0}")]
    public void SettingsLoadWarning(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadWarning, message);
    }

    [Event(EvtSettingsLoadError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The precision scrolling settings could not be saved or applied\nmessage={0}")]
    public void SettingsLoadError(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadError, message);
    }
}
