using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Input.Trackpad;

[EventSource(Name = "Deckle-Trackpad")]
public sealed class DeckleTrackpadSource : DeckleEventSource
{
    public static readonly DeckleTrackpadSource Log = new();

    private DeckleTrackpadSource() { }

    internal static bool IsInputActivityDetailEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsDetailEnabled(
            OperationalLogActivity.Input, Log, level, keywords);

    public const int EvtDragStarted              = 4;
    public const int EvtDragEnded                = 5;
    public const int EvtTapIgnored               = 6;
    public const int EvtGesturesNeutralized      = 8;
    public const int EvtGesturesNeutralizedDetail = 9;
    public const int EvtGesturesRestored         = 10;
    public const int EvtEngineStarted            = 18;
    public const int EvtEngineStopped            = 19;
    public const int EvtInjectionFailed          = 20;
    public const int EvtInjectionIncidentEnded   = 21;
    public const int EvtGestureWriteFailed       = 22;
    public const int EvtGestureStateUnreadable   = 23;
    public const int EvtActFailed                = 27;
    public const int EvtPrimaryReleaseFailed     = 29;
    public const int EvtSettingsLoadWarning = 30;
    public const int EvtSettingsLoadError = 31;
    public const int EvtPressWithheld            = 32;

    [Event(EvtEngineStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Three-finger drag enabled")]
    public void EngineStarted(double drag_speed, bool touchpad)
    {
        if (IsEnabled()) WriteEvent(EvtEngineStarted, drag_speed, touchpad);
    }

    [Event(EvtEngineStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Three-finger drag disabled")]
    public void EngineStopped(string outcome, long drags)
    {
        if (IsEnabled()) WriteEvent(EvtEngineStopped, outcome, drags);
    }

    [Event(EvtDragStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A trackpad drag started")]
    public void DragStarted()
    {
        if (IsInputActivityDetailEnabled(
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtDragStarted);
    }

    [Event(EvtDragEnded,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "reason={0} | duration_ms={1} | moves={2}")]
    public void DragEnded(string reason, double duration_ms, int moves)
    {
        if (IsInputActivityDetailEnabled(
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtDragEnded, reason, duration_ms, moves);
    }

    [Event(EvtTapIgnored,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A three-finger tap was ignored")]
    public void TapIgnored()
    {
        if (IsInputActivityDetailEnabled(
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtTapIgnored);
    }

    [Event(EvtPressWithheld,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "reason={0} | elapsed_ms={1}")]
    public void PressWithheld(string reason, double elapsed_ms)
    {
        if (IsInputActivityDetailEnabled(
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtPressWithheld, reason, elapsed_ms);
    }

    [Event(EvtInjectionFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Windows refused the trackpad's mouse input, so it does not reach the focused app\naction={0} | win32_error={1}")]
    public void InjectionFailed(string action, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtInjectionFailed, action, win32_error);
    }

    [Event(EvtPrimaryReleaseFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "The mouse button could not be released after a drag, so Windows may still see it held\nwin32_error={0}")]
    public void PrimaryReleaseFailed(int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtPrimaryReleaseFailed, win32_error);
    }

    [Event(EvtInjectionIncidentEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "Mouse injection incident ended")]
    public void InjectionIncidentEnded(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtInjectionIncidentEnded, reason);
    }

    [Event(EvtGesturesNeutralized,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "Windows three-finger gestures neutralized")]
    public void GesturesNeutralized()
    {
        if (IsEnabled()) WriteEvent(EvtGesturesNeutralized);
    }

    [Event(EvtGesturesNeutralizedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "backup_values={0}")]
    public void GesturesNeutralizedDetail(string backup_values)
    {
        if (IsEnabled()) WriteEvent(EvtGesturesNeutralizedDetail, backup_values);
    }

    [Event(EvtGesturesRestored,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "Windows three-finger gestures restored")]
    public void GesturesRestored()
    {
        if (IsEnabled()) WriteEvent(EvtGesturesRestored);
    }

    [Event(EvtGestureWriteFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "The touchpad gesture settings could not be written, so Windows keeps its previous gestures\noperation={0} | reason={1} | ex_type={2} | ex_message={3}")]
    public void GestureWriteFailed(string operation, string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtGestureWriteFailed, operation, reason, ex_type, ex_message);
    }

    [Event(EvtGestureStateUnreadable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "The touchpad gesture state could not be read, so the page shows off, which may not match Windows\nquery={0} | ex_type={1} | ex_message={2}")]
    public void GestureStateUnreadable(string query, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtGestureStateUnreadable, query, ex_type, ex_message);
    }

    [Event(EvtActFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A trackpad action from Settings failed and did not run\nact={0} | ex_type={1} | ex_message={2}")]
    public void ActFailed(string act, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtActFailed, act, ex_type, ex_message);
    }

    [Event(EvtSettingsLoadWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The trackpad settings store worked around a problem\nmessage={0}")]
    public void SettingsLoadWarning(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadWarning, message);
    }

    [Event(EvtSettingsLoadError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The trackpad settings could not be saved or applied\nmessage={0}")]
    public void SettingsLoadError(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadError, message);
    }
}
