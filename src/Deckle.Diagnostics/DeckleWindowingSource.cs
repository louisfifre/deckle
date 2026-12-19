using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-Windowing")]
public sealed class DeckleWindowingSource : DeckleEventSource
{
    public static readonly DeckleWindowingSource Log = new();

    private DeckleWindowingSource() { }

    private bool IsWindowingDetailEnabled()
        => OperationalLogAdmission.IsEnabled(OperationalLogActivity.Windowing)
        && IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Windowing);

    public const int EvtWindowPositioned     = 1;
    public const int EvtOverlaySlotAssigned  = 2;
    public const int EvtPopupAnchored        = 3;
    public const int EvtWindowZOrderState    = 4;
    public const int EvtWindowLoadComplete   = 7;
    public const int EvtWindowShowFailed     = 8;
    public const int EvtWindowPlacementFailed = 9;
    public const int EvtWindowFailureRepeated = 10;
    public const int EvtWindowFailureRecovered = 11;
    public const int EvtWindowCreated        = 13;
    public const int EvtWindowOpenFailed     = 14;
    public const int EvtWindowOperationFailed = 15;

    [Event(EvtWindowPositioned,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "window={0} | hmon=0x{1:X} | dpi={2} | anchor={3} | pos_x={4} | pos_y={5} | size_w={6} | size_h={7}")]
    public void WindowPositioned(
        string window, long hmon, int dpi, string anchor,
        int pos_x, int pos_y, int size_w, int size_h)
    {
        if (!IsWindowingDetailEnabled()) return;
        WriteEvent(EvtWindowPositioned, window, hmon, dpi, anchor, pos_x, pos_y, size_w, size_h);
    }

    [Event(EvtOverlaySlotAssigned,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "slot={0} | hmon=0x{1:X} | pos_x={2} | pos_y={3} | size_w={4} | size_h={5}")]
    public void OverlaySlotAssigned(
        int slot, long hmon,
        int pos_x, int pos_y, int size_w, int size_h)
    {
        if (!IsWindowingDetailEnabled()) return;
        WriteEvent(EvtOverlaySlotAssigned, slot, hmon, pos_x, pos_y, size_w, size_h);
    }

    [Event(EvtPopupAnchored,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "popup={0} | parent_rect={1} | pos_x={2} | pos_y={3} | size_w={4} | size_h={5}")]
    public void PopupAnchored(
        string popup, string parent_rect,
        int pos_x, int pos_y, int size_w, int size_h)
    {
        if (!IsWindowingDetailEnabled()) return;
        WriteEvent(EvtPopupAnchored, popup, parent_rect, pos_x, pos_y, size_w, size_h);
    }

    [Event(EvtWindowZOrderState,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "window={0} | stage={1} | visible={2} | topmost={3} | previous_visible={4} | previous_topmost={5} | foreground_pid={6} | foreground_class={7} | previous_hwnd=0x{8:X} | previous_pid={9} | previous_class={10} | visible_above_count={11} | first_visible_above_pid={12} | first_visible_above_class={13} | first_visible_above_topmost={14} | occluding_above_count={15} | first_occluding_above_pid={16} | first_occluding_above_class={17} | first_occluding_above_topmost={18} | setpos_ok={19} | last_error={20}")]
    public void WindowZOrderState(
        string window, string stage,
        bool visible, bool topmost,
        bool previous_visible, bool previous_topmost,
        long foreground_pid, string foreground_class,
        long previous_hwnd, long previous_pid, string previous_class,
        int visible_above_count,
        long first_visible_above_pid,
        string first_visible_above_class,
        bool first_visible_above_topmost,
        int occluding_above_count,
        long first_occluding_above_pid,
        string first_occluding_above_class,
        bool first_occluding_above_topmost,
        bool setpos_ok, int last_error)
    {
        if (!IsWindowingDetailEnabled()) return;
        WriteEvent(
            EvtWindowZOrderState,
            window, stage, visible, topmost,
            previous_visible, previous_topmost,
            foreground_pid, foreground_class,
            previous_hwnd, previous_pid, previous_class,
            visible_above_count,
            first_visible_above_pid,
            first_visible_above_class,
            first_visible_above_topmost,
            occluding_above_count,
            first_occluding_above_pid,
            first_occluding_above_class,
            first_occluding_above_topmost,
            setpos_ok, last_error);
    }

    [Event(EvtWindowLoadComplete,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Tags = ObservationTags.Summary,
           Message = "window={0} | load_ms={1}")]
    public void WindowLoadComplete(string window, long load_ms)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Windowing)) return;
        WriteEvent(EvtWindowLoadComplete, window, load_ms);
    }

    [Event(EvtWindowShowFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "A window failed to show\nwindow={0} | stage={1} | hr=0x{2:X8} | win32_error={3} | ex_type={4} | ex_message={5}")]
    public void WindowShowFailed(
        string window, string stage, int hr, int win32_error, string ex_type, string ex_message)
    {
        if (!IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Windowing)) return;
        WriteEvent(EvtWindowShowFailed, window, stage, hr, win32_error, ex_type, ex_message);
    }

    [Event(EvtWindowPlacementFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "A window could not be placed\nwindow={0} | stage={1} | hr=0x{2:X8} | win32_error={3} | ex_type={4} | ex_message={5}")]
    public void WindowPlacementFailed(
        string window, string stage, int hr, int win32_error, string ex_type, string ex_message)
    {
        if (!IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Windowing)) return;
        WriteEvent(EvtWindowPlacementFailed, window, stage, hr, win32_error, ex_type, ex_message);
    }

    [Event(EvtWindowFailureRepeated,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "window={0} | stage={1} | failures={2} | hr=0x{3:X8} | win32_error={4}")]
    public void WindowFailureRepeated(string window, string stage, int failures, int hr, int win32_error)
    {
        if (!IsWindowingDetailEnabled()) return;
        WriteEvent(EvtWindowFailureRepeated, window, stage, failures, hr, win32_error);
    }

    [Event(EvtWindowFailureRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Windowing,
           Tags = ObservationTags.Milestone,
           Message = "A window shows and places again")]
    public void WindowFailureRecovered(string window, string stage, int failures)
    {
        if (!IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Windowing)) return;
        WriteEvent(EvtWindowFailureRecovered, window, stage, failures);
    }

    [Event(EvtWindowCreated,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Window created")]
    public void WindowCreated(string window)
    {
        if (IsEnabled()) WriteEvent(EvtWindowCreated, window);
    }

    [Event(EvtWindowOpenFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A window could not be opened\nwindow={0} | ex_type={1} | ex_message={2}")]
    public void WindowOpenFailed(string window, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtWindowOpenFailed, window, ex_type, ex_message);
    }

    [Event(EvtWindowOperationFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "A window step failed, and the window works on\nwindow={0} | operation={1} | reason={2} | ex_type={3} | ex_message={4}")]
    public void WindowOperationFailed(string window, string operation, string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtWindowOperationFailed, window, operation, reason, ex_type, ex_message);
    }
}