using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Shell.TaskbarCover;

[EventSource(Name = "Deckle-TaskbarCover")]
public sealed class DeckleShellTaskbarCoverSource : DeckleEventSource
{
    public static readonly DeckleShellTaskbarCoverSource Log = new();

    private DeckleShellTaskbarCoverSource() { }

    private bool IsWindowingDetailEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsDetailEnabled(
            OperationalLogActivity.Windowing, this, level, keywords);

    public const int EvtHostStarted             = 1;
    public const int EvtHostStartedDetail       = 2;
    public const int EvtHostStopped             = 5;
    public const int EvtHostStopTimedOut        = 6;
    public const int EvtLayoutRebuilt           = 7;
    public const int EvtLayoutRebuiltDetail     = 8;
    public const int EvtLayoutQueryFailed       = 9;
    public const int EvtCoverSuppressed         = 12;
    public const int EvtCoverSuppressedDetail   = 13;
    public const int EvtCoverUnsuppressed       = 14;
    public const int EvtSystemSuspended         = 15;
    public const int EvtSystemSuspendedDetail   = 16;
    public const int EvtSystemResumed           = 17;
    public const int EvtSystemResumedDetail     = 18;
    public const int EvtLayoutQueryRecovered    = 24;
    public const int EvtCoverUnsuppressedDetail = 26;
    public const int EvtHostStartFailed         = 31;
    public const int EvtSessionNotifyFailed     = 33;
    public const int EvtSettingsLoadWarning = 36;
    public const int EvtSettingsLoadError = 37;
    public const int EvtTaskbarFaded            = 38;
    public const int EvtTaskbarRestored         = 39;
    public const int EvtFadeFailed              = 40;
    public const int EvtFadeRecovered           = 41;
    public const int EvtUnderlayShown           = 42;
    public const int EvtUnderlayHidden          = 43;
    public const int EvtUnderlayFailed          = 44;
    public const int EvtUnderlayRecovered       = 45;
    public const int EvtUnderlayEdgeReadFailed  = 46;
    public const int EvtUnderlayDecision        = 47;
    public const int EvtUnderlayEdgeReaderStarted = 48;
    public const int EvtUnderlayEdgeOutcome     = 49;

    [NonEvent]
    public bool IsUnderlayDetailEnabled()
        => IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Windowing);

    [Event(EvtHostStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Host started")]
    public void HostStarted()
    {
        if (IsEnabled()) WriteEvent(EvtHostStarted);
    }

    [Event(EvtHostStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "hwnd=0x{0:X} | thread_id={1}")]
    public void HostStartedDetail(long hwnd, long thread_id)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtHostStartedDetail, hwnd, thread_id);
    }

    [Event(EvtHostStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The taskbar cover failed to start, so the taskbar stays as Windows draws it\nreason={0} | ex_type={1} | ex_message={2}")]
    public void HostStartFailed(string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtHostStartFailed, reason, ex_type, ex_message);
    }

    [Event(EvtHostStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Host stopped")]
    public void HostStopped()
    {
        if (IsEnabled()) WriteEvent(EvtHostStopped);
    }

    [Event(EvtHostStopTimedOut,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The taskbar cover thread did not stop in time, so the cover cannot restart until it does")]
    public void HostStopTimedOut()
    {
        if (IsEnabled()) WriteEvent(EvtHostStopTimedOut);
    }

    [Event(EvtLayoutRebuilt,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "The taskbar cover layout was rebuilt")]
    public void LayoutRebuilt()
    {
        if (IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Windowing))
            WriteEvent(EvtLayoutRebuilt);
    }

    [Event(EvtLayoutRebuiltDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "band={0} | taskbars={1} | edge={2} | left={3} | top={4} | right={5} | bottom={6} | scale_percent={7} | reason={8}")]
    public void LayoutRebuiltDetail(int band, int taskbars, string edge, int left, int top, int right, int bottom, int scale_percent, string reason)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Windowing)) return;
        WriteEvent(EvtLayoutRebuiltDetail, band, taskbars, edge, left, top, right, bottom, scale_percent, reason);
    }

    [Event(EvtLayoutQueryFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "The taskbar could not be located — it stays as Windows draws it until it appears")]
    public void LayoutQueryFailed()
    {
        if (IsEnabled()) WriteEvent(EvtLayoutQueryFailed);
    }

    [Event(EvtLayoutQueryRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Windowing,
           Tags = ObservationTags.Milestone,
           Message = "Taskbar location recovered")]
    public void LayoutQueryRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtLayoutQueryRecovered);
    }

    [Event(EvtTaskbarFaded,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "band={0} | reason={1}")]
    public void TaskbarFaded(int band, string reason)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtTaskbarFaded, band, reason);
    }

    [Event(EvtTaskbarRestored,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "band={0} | reason={1}")]
    public void TaskbarRestored(int band, string reason)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtTaskbarRestored, band, reason);
    }

    [Event(EvtFadeFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "Windows refused the taskbar's opacity — that taskbar stays visible\nband={0} | win32_error={1}")]
    public void FadeFailed(int band, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtFadeFailed, band, win32_error);
    }

    [Event(EvtFadeRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Windowing,
           Tags = ObservationTags.Milestone,
           Message = "The taskbar fades again")]
    public void FadeRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtFadeRecovered);
    }

    [Event(EvtUnderlayShown,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "band={0} | reason={1}")]
    public void UnderlayShown(int band, string reason)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtUnderlayShown, band, reason);
    }

    [Event(EvtUnderlayHidden,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "band={0} | reason={1}")]
    public void UnderlayHidden(int band, string reason)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtUnderlayHidden, band, reason);
    }

    [Event(EvtUnderlayFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "Windows refused the strip under the taskbar — a faded taskbar shows the wallpaper beside a maximized app\nband={0} | win32_error={1}")]
    public void UnderlayFailed(int band, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtUnderlayFailed, band, win32_error);
    }

    [Event(EvtUnderlayRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Windowing,
           Tags = ObservationTags.Milestone,
           Message = "The strip under the taskbar shows again")]
    public void UnderlayRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtUnderlayRecovered);
    }

    [Event(EvtUnderlayEdgeReadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "Windows refused to let Deckle read the app's edge — the strip under the taskbar keeps its colour until another app is maximized\nband={0} | ex_type={1}")]
    public void UnderlayEdgeReadFailed(int band, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtUnderlayEdgeReadFailed, band, ex_type);
    }

    [Event(EvtUnderlayDecision,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "band={0} | reason={1} | layout_known={2} | system_suspended={3} | app_suppressed={4} | task_view={5} | foreground_process={6} | foreground_class={7} | foreground_maximized={8} | foreground_left_px={9} | foreground_top_px={10} | foreground_right_px={11} | foreground_bottom_px={12} | monitor_left_px={13} | monitor_top_px={14} | monitor_right_px={15} | monitor_bottom_px={16} | found_app={17} | found_process={18} | reject={19}")]
    public void UnderlayDecision(
        int band, string reason, bool layout_known, bool system_suspended, bool app_suppressed, bool task_view,
        string foreground_process, string foreground_class, bool foreground_maximized,
        int foreground_left_px, int foreground_top_px, int foreground_right_px, int foreground_bottom_px,
        int monitor_left_px, int monitor_top_px, int monitor_right_px, int monitor_bottom_px,
        bool found_app, string found_process, string reject)
    {
        if (!IsUnderlayDetailEnabled()) return;
        WriteEvent(EvtUnderlayDecision,
            band, reason, layout_known, system_suspended, app_suppressed, task_view,
            foreground_process, foreground_class, foreground_maximized,
            foreground_left_px, foreground_top_px, foreground_right_px, foreground_bottom_px,
            monitor_left_px, monitor_top_px, monitor_right_px, monitor_bottom_px,
            found_app, found_process, reject);
    }

    [Event(EvtUnderlayEdgeReaderStarted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "band={0} | app_process={1} | side={2}")]
    public void UnderlayEdgeReaderStarted(int band, string app_process, string side)
    {
        if (!IsUnderlayDetailEnabled()) return;
        WriteEvent(EvtUnderlayEdgeReaderStarted, band, app_process, side);
    }

    [Event(EvtUnderlayEdgeOutcome,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "band={0} | app_process={1} | color={2} | varied={3} | shows_backdrop={4} | blur={5}")]
    public void UnderlayEdgeOutcome(int band, string app_process, string color, bool varied, bool shows_backdrop, bool blur)
    {
        if (!IsUnderlayDetailEnabled()) return;
        WriteEvent(EvtUnderlayEdgeOutcome, band, app_process, color, varied, shows_backdrop, blur);
    }

    [Event(EvtCoverSuppressed,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar cover stands down for a fullscreen app")]
    public void CoverSuppressed()
    {
        if (IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtCoverSuppressed);
    }

    [Event(EvtCoverSuppressedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "band={0} | stage={1}")]
    public void CoverSuppressedDetail(int band, string stage)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtCoverSuppressedDetail, band, stage);
    }

    [Event(EvtCoverUnsuppressed,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar cover is back after the fullscreen app left")]
    public void CoverUnsuppressed()
    {
        if (IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtCoverUnsuppressed);
    }

    [Event(EvtCoverUnsuppressedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "band={0}")]
    public void CoverUnsuppressedDetail(int band)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtCoverUnsuppressedDetail, band);
    }

    [Event(EvtSystemSuspended,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar cover is parked for sleep or lock")]
    public void SystemSuspended()
    {
        if (IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtSystemSuspended);
    }

    [Event(EvtSystemSuspendedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "reason={0}")]
    public void SystemSuspendedDetail(string reason)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtSystemSuspendedDetail, reason);
    }

    [Event(EvtSystemResumed,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar cover resumed after sleep or unlock")]
    public void SystemResumed()
    {
        if (IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtSystemResumed);
    }

    [Event(EvtSystemResumedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "reason={0}")]
    public void SystemResumedDetail(string reason)
    {
        if (!IsWindowingDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtSystemResumedDetail, reason);
    }

    [Event(EvtSessionNotifyFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Session change notifications unavailable — the cover will not pause on lock\nwin32_error={0}")]
    public void SessionNotifyFailed(int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtSessionNotifyFailed, win32_error);
    }

    [Event(EvtSettingsLoadWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar cover settings store worked around a problem\nmessage={0}")]
    public void SettingsLoadWarning(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadWarning, message);
    }

    [Event(EvtSettingsLoadError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar cover settings could not be saved or applied\nmessage={0}")]
    public void SettingsLoadError(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadError, message);
    }
}
