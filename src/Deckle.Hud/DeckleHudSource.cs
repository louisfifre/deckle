using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Hud;

[EventSource(Name = "Deckle-Hud")]
public sealed class DeckleHudSource : DeckleEventSource
{
    public static readonly DeckleHudSource Log = new();

    public const int EvtStateChanged        = 2;
    public const int EvtFadeInStarted       = 3;
    public const int EvtProximityRollup     = 6;
    public const int EvtRevealGeometry      = 10;
    public const int EvtTranscriptPanelVisibilityChanged = 12;
    public const int EvtRevealMaskDegraded        = 14;
    public const int EvtRevealBuildAttemptFailed  = 15;
    public const int EvtRevealMaskRecovered       = 16;
    public const int EvtRevealBuildEnded          = 17;
    public const int EvtStrokeCreationFailed      = 18;
    public const int EvtStrokeCreationRecovered   = 19;
    public const int EvtStrokeCreationAttemptFailed = 20;
    public const int EvtHudDisplaySuppressed      = 23;
    public const int EvtOverlayCardChanged        = 24;
    public const int EvtCleanupFailed             = 25;
    public const int EvtFadeInEnded               = 26;
    public const int EvtHudFirstFramePresented    = 29;
    public const int EvtBackdropThemeCopyFailed   = 30;
    public const int EvtThemeMissRepaired         = 31;
    public const int EvtThemeMissPersisted        = 32;
    public const int EvtSurfaceCoveredRepaired    = 33;
    public const int EvtSurfaceTheme              = 34;
    public const int EvtSurfacePlacement          = 35;

    [NonEvent]
    public bool IsHudDetailEnabled(EventKeywords keywords)
        => OperationalLogAdmission.IsDetailEnabled(
            OperationalLogActivity.Windowing, this, EventLevel.Verbose, keywords);

    [Event(EvtRevealMaskDegraded,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The digit reveal fell back to the flat accent\nattempts={0} | ex_type={1} | ex_message={2}")]
    public void RevealMaskDegraded(int attempts, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtRevealMaskDegraded, attempts, ex_type, ex_message);
    }

    [Event(EvtRevealMaskRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The digit reveal builds again")]
    public void RevealMaskRecovered(int attempts)
    {
        if (IsEnabled()) WriteEvent(EvtRevealMaskRecovered, attempts);
    }

    [Event(EvtRevealBuildAttemptFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "attempt={0} | ex_type={1} | ex_message={2}")]
    public void RevealBuildAttemptFailed(int attempt, string ex_type, string ex_message)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtRevealBuildAttemptFailed, attempt, ex_type, ex_message);
    }

    [Event(EvtRevealBuildEnded,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "outcome={0} | attempts={1}")]
    public void RevealBuildEnded(string outcome, int attempts)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtRevealBuildEnded, outcome, attempts);
    }

    [Event(EvtRevealGeometry,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "cell_w={0} | cell_h={1} | offset_x={2} | offset_y={3} | host_w={4} | host_h={5}")]
    public void RevealGeometry(double cell_w, double cell_h, double offset_x, double offset_y, double host_w, double host_h)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtRevealGeometry, cell_w, cell_h, offset_x, offset_y, host_w, host_h);
    }

    [Event(EvtStrokeCreationFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Cannot build the HUD processing stroke\nphase={0} | variant={1} | ex_type={2} | ex_message={3}")]
    public void StrokeCreationFailed(string phase, string variant, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtStrokeCreationFailed, phase, variant, ex_type, ex_message);
    }

    [Event(EvtStrokeCreationAttemptFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "phase={0} | variant={1} | ex_type={2} | ex_message={3}")]
    public void StrokeCreationAttemptFailed(string phase, string variant, string ex_type, string ex_message)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtStrokeCreationAttemptFailed, phase, variant, ex_type, ex_message);
    }

    [Event(EvtStrokeCreationRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The HUD processing stroke builds again")]
    public void StrokeCreationRecovered(int failures)
    {
        if (IsEnabled()) WriteEvent(EvtStrokeCreationRecovered, failures);
    }

    [Event(EvtHudDisplaySuppressed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "surface={0} | state={1} | severity={2} | reason={3}")]
    public void HudDisplaySuppressed(string surface, string state, int severity, string reason)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtHudDisplaySuppressed, surface, state, severity, reason);
    }

    [Event(EvtOverlayCardChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "change={0} | slot={1} | severity={2} | cards={3}")]
    public void OverlayCardChanged(string change, int slot, int severity, int cards)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtOverlayCardChanged, change, slot, severity, cards);
    }

    [Event(EvtCleanupFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An overlay card could not be closed and may stay on screen\nwhat={0} | ex_type={1} | ex_message={2}")]
    public void CleanupFailed(string what, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtCleanupFailed, what, ex_type, ex_message);
    }

    [Event(EvtBackdropThemeCopyFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The HUD material could not read its window's theme and took its content's theme\nex_type={0} | hresult={1} | fallback_theme={2}")]
    public void BackdropThemeCopyFailed(string ex_type, int hresult, string fallback_theme)
    {
        if (IsEnabled()) WriteEvent(EvtBackdropThemeCopyFailed, ex_type, hresult, fallback_theme);
    }

    [Event(EvtThemeMissRepaired,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A HUD surface missed a theme switch and was brought back to the expected theme\nsurface={0} | expected={1} | root_theme={2} | material_theme={3}")]
    public void ThemeMissRepaired(string surface, string expected, string root_theme, string material_theme)
    {
        if (IsEnabled()) WriteEvent(EvtThemeMissRepaired, surface, expected, root_theme, material_theme);
    }

    [Event(EvtThemeMissPersisted,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A HUD surface missed a theme switch and still shows the wrong theme after a repair\nsurface={0} | expected={1} | root_theme={2} | material_theme={3}")]
    public void ThemeMissPersisted(string surface, string expected, string root_theme, string material_theme)
    {
        if (IsEnabled()) WriteEvent(EvtThemeMissPersisted, surface, expected, root_theme, material_theme);
    }

    [Event(EvtSurfaceCoveredRepaired,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A window landed above a visible HUD surface and the surface was put back on top\nsurface={0} | above_process={1} | above_class={2}")]
    public void SurfaceCoveredRepaired(string surface, string above_process, string above_class)
    {
        if (IsEnabled()) WriteEvent(EvtSurfaceCoveredRepaired, surface, above_process, above_class);
    }

    [Event(EvtSurfaceTheme,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "surface={0} | setting={1} | system_apps_theme={2} | requested_theme={3} | actual_theme={4} | material_theme={5} | high_contrast={6} | primary_color={7} | secondary_color={8}")]
    public void SurfaceTheme(
        string surface, string setting, string system_apps_theme, string requested_theme, string actual_theme,
        string material_theme, bool high_contrast, string primary_color, string secondary_color)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtSurfaceTheme,
            surface, setting, system_apps_theme, requested_theme, actual_theme,
            material_theme, high_contrast, primary_color, secondary_color);
    }

    [Event(EvtSurfacePlacement,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "surface={0} | monitor_left_px={1} | monitor_top_px={2} | monitor_right_px={3} | monitor_bottom_px={4} | work_left_px={5} | work_top_px={6} | work_right_px={7} | work_bottom_px={8} | left_px={9} | top_px={10} | right_px={11} | bottom_px={12} | taskbar_edge={13} | taskbar_left_px={14} | taskbar_top_px={15} | taskbar_right_px={16} | taskbar_bottom_px={17} | taskbar_autohide={18} | foreground_process={19} | foreground_class={20} | foreground_fullscreen={21} | foreground_left_px={22} | foreground_top_px={23} | foreground_right_px={24} | foreground_bottom_px={25} | topmost={26}")]
    public void SurfacePlacement(
        string surface,
        int monitor_left_px, int monitor_top_px, int monitor_right_px, int monitor_bottom_px,
        int work_left_px, int work_top_px, int work_right_px, int work_bottom_px,
        int left_px, int top_px, int right_px, int bottom_px,
        string taskbar_edge, int taskbar_left_px, int taskbar_top_px, int taskbar_right_px, int taskbar_bottom_px,
        bool taskbar_autohide, string foreground_process, string foreground_class, string foreground_fullscreen,
        int foreground_left_px, int foreground_top_px, int foreground_right_px, int foreground_bottom_px,
        bool topmost)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Windowing)) return;
        WriteEvent(EvtSurfacePlacement,
            surface,
            monitor_left_px, monitor_top_px, monitor_right_px, monitor_bottom_px,
            work_left_px, work_top_px, work_right_px, work_bottom_px,
            left_px, top_px, right_px, bottom_px,
            taskbar_edge, taskbar_left_px, taskbar_top_px, taskbar_right_px, taskbar_bottom_px,
            taskbar_autohide, foreground_process, foreground_class, foreground_fullscreen,
            foreground_left_px, foreground_top_px, foreground_right_px, foreground_bottom_px,
            topmost);
    }

    [Event(EvtStateChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "from={0} | to={1} | reason={2} | alpha={3} | dpi={4}")]
    public void StateChanged(string from, string to, string reason, byte alpha, int dpi)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtStateChanged, from, to, reason, alpha, dpi);
    }

    [Event(EvtHudFirstFramePresented,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Summary,
           Message = "The HUD reached the screen")]
    public void HudFirstFramePresented(string state, int hud_visible_ms)
    {
        if (IsEnabled()) WriteEvent(EvtHudFirstFramePresented, state, hud_visible_ms);
    }

    [Event(EvtTranscriptPanelVisibilityChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "shown={0} | side={1} | chars={2}")]
    public void TranscriptPanelVisibilityChanged(bool shown, string side, int chars)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtTranscriptPanelVisibilityChanged, shown, side, chars);
    }

    [Event(EvtFadeInStarted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "scope={0} | duration_ms={1} | from_alpha={2} | to_alpha={3}")]
    public void FadeInStarted(string scope, int duration_ms, byte from_alpha, byte to_alpha)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtFadeInStarted, scope, duration_ms, from_alpha, to_alpha);
    }

    [Event(EvtFadeInEnded,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "scope={0} | outcome={1} | elapsed_ms={2} | alpha={3}")]
    public void FadeInEnded(string scope, string outcome, int elapsed_ms, byte alpha)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtFadeInEnded, scope, outcome, elapsed_ms, alpha);
    }

    [Event(EvtProximityRollup,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Message = "duration_ms={0} | samples={1} | min_alpha={2} | max_alpha={3} | p50_cursor_dist_dip={4} | p95_cursor_dist_dip={5}")]
    public void ProximityRollup(int duration_ms, int samples, byte min_alpha, byte max_alpha, int p50_cursor_dist_dip, int p95_cursor_dist_dip)
    {
        if (!IsHudDetailEnabled((EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtProximityRollup, duration_ms, samples, min_alpha, max_alpha, p50_cursor_dist_dip, p95_cursor_dist_dip);
    }
}
