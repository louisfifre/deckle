using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell.Foreground;
using Deckle.Shell.TaskbarCover;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

public sealed partial class TaskbarCoverHost
{
    private void OnForegroundChanged(ForegroundState state)
    {
        if (_running) PostMessage(_hwnd, WM_APP_FOREGROUND, IntPtr.Zero, IntPtr.Zero);
    }

    private void ApplyForeground(ForegroundState state)
    {
        if (_systemSuspended || !_layoutKnown) return;

        foreach (var band in _bands) UpdateAppSuppressed(band, state);
        _underlaySettleUntil = Environment.TickCount64 + UnderlaySettleMs;
        RefreshUnderlays("foreground");
    }

    private void RebuildLayout(string reason)
    {
        var placements = TaskbarLocator.Locate();
        if (placements.Count == 0)
        {
            if (!_layoutFailureLogged)
            {
                DeckleShellTaskbarCoverSource.Log.LayoutQueryFailed();
                _layoutFailureLogged = true;
            }
            _layoutKnown = false;
            foreach (var band in _bands) UpdateCover(band, "layout_unknown");
            RefreshUnderlays("layout_unknown");
            return;
        }
        if (_layoutFailureLogged)
            DeckleShellTaskbarCoverSource.Log.LayoutQueryRecovered();
        _layoutFailureLogged = false;

        while (_bands.Count > placements.Count) DropBand(_bands[^1]);
        while (_bands.Count < placements.Count) _bands.Add(new CoverBand(_bands.Count));

        int approachDip = _requestedApproachDip;
        _layoutKnown = true;
        _approachDip = approachDip;

        bool anyPlaced = false;
        for (int i = 0; i < _bands.Count; i++)
        {
            var band = _bands[i];
            var placement = placements[i];

            // WM_DISPLAYCHANGE can invalidate monitor handles under an unchanged taskbar rect, so re-read geometry anyway.
            if (!band.PlacementDiffers(placement, approachDip))
            {
                UpdateAppSuppressed(band, _foreground.Current);
                continue;
            }

            if (band.Taskbar != placement.Taskbar)
                ApplyTaskbarAlpha(band, TaskbarFade.Opaque, "taskbar_changed");
            band.Place(placement, approachDip);
            anyPlaced = true;
            DeckleShellTaskbarCoverSource.Log.LayoutRebuiltDetail(
                band.Index, placements.Count, band.Edge.ToString(),
                band.Rect.left, band.Rect.top, band.Rect.right, band.Rect.bottom,
                (int)Math.Round(band.DpiScale * 100), reason);

            ResetZoneStateFromCursor(band);
            UpdateAppSuppressed(band, _foreground.Current);
            UpdateCover(band, "layout_rebuilt");
        }

        if (anyPlaced) DeckleShellTaskbarCoverSource.Log.LayoutRebuilt();
        RefreshUnderlays("layout_rebuilt");
    }

    private void DropBand(CoverBand band)
    {
        ApplyTaskbarAlpha(band, TaskbarFade.Opaque, "taskbar_gone");
        DisposeUnderlay(band);
        _bands.Remove(band);
        PublishFaded();
    }

    private void ResetZoneStateFromCursor(CoverBand band)
    {
        byte level = _layoutKnown && NativeMethods.GetCursorPos(out var p)
            ? band.LevelAt(p)
            : (byte)0;
        band.SetLevel(level);
    }

    private void EnterSuspendedState(string reason)
    {
        if (_systemSuspended) return;
        _systemSuspended = true;

        foreach (var band in _bands) UpdateCover(band, "suspended");
        RefreshUnderlays("suspended");
        DeckleShellTaskbarCoverSource.Log.SystemSuspended();
        DeckleShellTaskbarCoverSource.Log.SystemSuspendedDetail(reason);
    }

    private void ExitSuspendedState(string reason)
    {
        if (!_systemSuspended) return;
        _systemSuspended = false;

        foreach (var band in _bands)
        {
            ResetZoneStateFromCursor(band);
            UpdateAppSuppressed(band, _foreground.Current);
            UpdateCover(band, "resumed");
        }
        RefreshUnderlays("resumed");
        DeckleShellTaskbarCoverSource.Log.SystemResumed();
        DeckleShellTaskbarCoverSource.Log.SystemResumedDetail(reason);
    }

    private void UpdateAppSuppressed(CoverBand band, ForegroundState state)
    {
        bool focused = CoverSuppression.TaskbarFocused(state, band.Taskbar);
        if (focused != band.TaskbarFocused)
        {
            band.TaskbarFocused = focused;
            UpdateCover(band, focused ? "taskbar_focused" : "taskbar_unfocused");
        }

        bool suppressed = CoverSuppression.Applies(state, band.Monitor);
        if (suppressed == band.AppSuppressed) return;
        band.AppSuppressed = suppressed;
        if (suppressed)
        {
            DeckleShellTaskbarCoverSource.Log.CoverSuppressed();
            DeckleShellTaskbarCoverSource.Log.CoverSuppressedDetail(
                band.Index,
                state.Fullscreen == FullscreenStage.NotificationState
                    ? "notification_state" : "fullscreen_geometry");
        }
        else
        {
            DeckleShellTaskbarCoverSource.Log.CoverUnsuppressed();
            DeckleShellTaskbarCoverSource.Log.CoverUnsuppressedDetail(band.Index);
        }
        UpdateCover(band, suppressed ? "fullscreen_enter" : "fullscreen_exit");
    }
}
