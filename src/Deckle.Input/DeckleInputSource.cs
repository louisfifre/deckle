using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Input;

[EventSource(Name = "Deckle-Input")]
public sealed class DeckleInputSource : DeckleEventSource
{
    public static readonly DeckleInputSource Log = new();

    private DeckleInputSource() { }

    internal static bool IsAutocorrectDetailEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsScopedDetailEnabled(
            OperationalLogActivity.Autocorrect, Log, level, keywords);

    internal static bool IsInputActivityDetailEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsDetailEnabled(
            OperationalLogActivity.Input, Log, level, keywords);

    internal static bool IsAutocorrectSummaryEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsScopedSummaryEnabled(
            OperationalLogActivity.Autocorrect, Log, level, keywords);

    internal const string TouchpadHost = "touchpad";
    internal const string KeyboardHost = "keyboard";

    public const int EvtTouchpadDetected         = 4;
    public const int EvtTouchpadDetectedDetail   = 5;
    public const int EvtTouchpadAbsent           = 6;
    public const int EvtTouchpadArrived          = 7;
    public const int EvtTouchpadRemoved          = 8;
    public const int EvtKeyboardRollup           = 24;
    public const int EvtHostStarted                = 35;
    public const int EvtHostStartedDetail          = 36;
    public const int EvtHostStopped                = 37;
    public const int EvtHostStartFailed            = 38;
    public const int EvtKeyboardHostStarted        = 39;
    public const int EvtKeyboardHostStartedDetail  = 40;
    public const int EvtKeyboardHostStopped        = 41;
    public const int EvtKeyboardHostStartFailed    = 42;
    public const int EvtInputPumpFailed            = 43;
    public const int EvtHostStopTimedOut           = 44;
    public const int EvtParserCreateFailed         = 45;
    public const int EvtMouseHookFailed            = 46;
    public const int EvtMouseHookSilenceStarted    = 47;
    public const int EvtMouseHookSilenceEnded      = 48;
    public const int EvtInputRelayDegraded         = 49;
    public const int EvtInputRelayRecovered        = 50;
    public const int EvtTouchpadEnumerationFailed  = 58;

    [Event(EvtHostStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Raw input host started")]
    public void HostStarted(int touchpads)
    {
        if (IsEnabled()) WriteEvent(EvtHostStarted, touchpads);
    }

    [Event(EvtHostStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "hwnd={0} | thread_id={1}")]
    public void HostStartedDetail(long hwnd, long thread_id)
    {
        if (IsEnabled()) WriteEvent(EvtHostStartedDetail, hwnd, thread_id);
    }

    [Event(EvtHostStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Raw input host stopped")]
    public void HostStopped(string outcome, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtHostStopped, outcome, reason);
    }

    [Event(EvtHostStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Raw Input host could not start, so the input features that rely on it are off\nex_type={0} | ex_message={1} | win32_error={2}")]
    public void HostStartFailed(string ex_type, string ex_message, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtHostStartFailed, ex_type, ex_message, win32_error);
    }

    [Event(EvtTouchpadDetected,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Touchpad detected")]
    public void TouchpadDetected()
    {
        if (IsEnabled()) WriteEvent(EvtTouchpadDetected);
    }

    [Event(EvtTouchpadDetectedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "name={0} | vendor_id=0x{1:X4} | product_id=0x{2:X4} | x_min=[{3},{4}] | y_min=[{5},{6}] | contact_slots={7} | report_bytes={8}")]
    public void TouchpadDetectedDetail(
        string name, uint vendor_id, uint product_id,
        int x_min, int x_max, int y_min, int y_max,
        int contact_slots, int report_bytes)
    {
        if (IsEnabled()) WriteEvent(EvtTouchpadDetectedDetail,
            name, vendor_id, product_id, x_min, x_max, y_min, y_max, contact_slots, report_bytes);
    }

    [Event(EvtTouchpadAbsent,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "No precision touchpad detected")]
    public void TouchpadAbsent()
    {
        if (IsEnabled()) WriteEvent(EvtTouchpadAbsent);
    }

    [Event(EvtTouchpadArrived,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Touchpad connected")]
    public void TouchpadArrived()
    {
        if (IsEnabled()) WriteEvent(EvtTouchpadArrived);
    }

    [Event(EvtTouchpadRemoved,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Touchpad disconnected")]
    public void TouchpadRemoved()
    {
        if (IsEnabled()) WriteEvent(EvtTouchpadRemoved);
    }

    [Event(EvtTouchpadEnumerationFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "The touchpad probe could not list the input devices\nstep={0} | win32_error={1}")]
    public void TouchpadEnumerationFailed(string step, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtTouchpadEnumerationFailed, step, win32_error);
    }

    [Event(EvtParserCreateFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A touchpad's report format could not be parsed, so its input is ignored\nreason={0}")]
    public void ParserCreateFailed(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtParserCreateFailed, reason);
    }

    [Event(EvtKeyboardHostStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Keyboard input host started")]
    public void KeyboardHostStarted(bool mouse_hook)
    {
        if (IsEnabled()) WriteEvent(EvtKeyboardHostStarted, mouse_hook);
    }

    [Event(EvtKeyboardHostStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "hwnd={0} | thread_id={1}")]
    public void KeyboardHostStartedDetail(long hwnd, long thread_id)
    {
        if (IsEnabled()) WriteEvent(EvtKeyboardHostStartedDetail, hwnd, thread_id);
    }

    [Event(EvtKeyboardHostStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Keyboard input host stopped")]
    public void KeyboardHostStopped(string outcome, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtKeyboardHostStopped, outcome, reason);
    }

    [Event(EvtKeyboardHostStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The keyboard input host could not start, so the features that read the keyboard are off\nex_type={0} | ex_message={1} | win32_error={2}")]
    public void KeyboardHostStartFailed(string ex_type, string ex_message, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtKeyboardHostStartFailed, ex_type, ex_message, win32_error);
    }

    [Event(EvtInputPumpFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An input host stopped unexpectedly, so it receives no more input until it restarts\nhost={0} | reason={1} | win32_error={2} | ex_type={3} | ex_message={4}")]
    public void InputPumpFailed(string host, string reason, int win32_error, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtInputPumpFailed, host, reason, win32_error, ex_type, ex_message);
    }

    [Event(EvtHostStopTimedOut,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Input host thread did not stop in time\nhost={0} | timeout_ms={1}")]
    public void HostStopTimedOut(string host, int timeout_ms)
    {
        if (IsEnabled()) WriteEvent(EvtHostStopTimedOut, host, timeout_ms);
    }

    [Event(EvtKeyboardRollup,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Tags = ObservationTags.Summary,
           Message = "keys={0} | injected_filtered={1} | pointer_downs={2} | wheel={3} | focus_changes={4}")]
    public void KeyboardRollup(int keys, int injected_filtered, int pointer_downs, int wheel, int focus_changes)
    {
        if (!IsAutocorrectSummaryEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtKeyboardRollup, keys, injected_filtered, pointer_downs, wheel, focus_changes);
    }

    [Event(EvtMouseHookFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The mouse wheel hook could not start, so the wheel cannot be intercepted\nwin32_error={0}")]
    public void MouseHookFailed(int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtMouseHookFailed, win32_error);
    }

    [Event(EvtMouseHookSilenceStarted,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "The mouse wheel hook stopped receiving input, so the wheel is no longer intercepted\nreason={0} | unpaired={1}")]
    public void MouseHookSilenceStarted(string reason, int unpaired)
    {
        if (IsEnabled()) WriteEvent(EvtMouseHookSilenceStarted, reason, unpaired);
    }

    [Event(EvtMouseHookSilenceEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "Mouse wheel hook receives input again")]
    public void MouseHookSilenceEnded(string reason, int unpaired)
    {
        if (IsEnabled()) WriteEvent(EvtMouseHookSilenceEnded, reason, unpaired);
    }

    [Event(EvtInputRelayDegraded,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The keyboard input host is dropping work, so some wheel or key input is missed\nreason={0} | win32_error={1} | occurrences={2}")]
    public void InputRelayDegraded(string reason, int win32_error, int occurrences)
    {
        if (IsEnabled()) WriteEvent(EvtInputRelayDegraded, reason, win32_error, occurrences);
    }

    [Event(EvtInputRelayRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Keyboard input host relays input again")]
    public void InputRelayRecovered(string reason, int occurrences)
    {
        if (IsEnabled()) WriteEvent(EvtInputRelayRecovered, reason, occurrences);
    }
}
