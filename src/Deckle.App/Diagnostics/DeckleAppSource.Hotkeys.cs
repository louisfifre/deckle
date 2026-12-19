using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.App;

public sealed partial class DeckleAppSource
{
    [Event(EvtHotkeyStart,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Dictation started")]
    public void HotkeyStart(int press_wait_ms)
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyStart, press_wait_ms);
    }

    [Event(EvtHotkeyStartDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "hotkey_label={0}")]
    public void HotkeyStartDetail(string hotkey_label)
    {
        if (!OperationalLogAdmission.IsDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture)) return;
        WriteEvent(EvtHotkeyStartDetail, hotkey_label);
    }

    [Event(EvtHotkeyStop,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Recording stop requested")]
    public void HotkeyStop()
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyStop);
    }

    [Event(EvtHotkeyRegistrationFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A hotkey could not be registered, so its shortcut does nothing\naction={0} | chord={1} | reason={2} | win32_error={3}")]
    public void HotkeyRegistrationFailed(string action, string chord, string reason, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyRegistrationFailed, action, chord, reason, win32_error);
    }

    [Event(EvtHotkeyPressIgnored,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Dictation hotkey ignored")]
    public void HotkeyPressIgnored(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyPressIgnored, reason);
    }

    [Event(EvtHotkeyRegistrationFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "action={0} | id={1} | modifiers=0x{2:X} | scancode=0x{3:X} | win32_error={4}")]
    public void HotkeyRegistrationFailedDetail(string action, int id, uint modifiers, uint scancode, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyRegistrationFailedDetail, action, id, modifiers, scancode, win32_error);
    }

    [Event(EvtHotkeyToggle,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Module switched from its hotkey")]
    public void HotkeyToggle()
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyToggle);
    }

    [Event(EvtHotkeyToggleDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "toggle={0}")]
    public void HotkeyToggleDetail(string toggle)
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyToggleDetail, toggle);
    }

}
