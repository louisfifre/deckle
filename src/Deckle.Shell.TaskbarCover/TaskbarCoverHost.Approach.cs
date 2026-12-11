using Deckle.Core;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

public sealed partial class TaskbarCoverHost
{
    public int ApproachDistanceDip
    {
        get => _requestedApproachDip;
        set
        {
            value = ApproachDistance.Clamp(value);
            if (_requestedApproachDip == value) return;
            _requestedApproachDip = value;
            if (_running) PostMessage(_hwnd, WM_APP_APPROACH, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private void OnLocationChange(
        IntPtr hWinEventHook, uint evt, IntPtr hwnd,
        int idObject, int idChild, uint idEventThread, uint dwmsEventTime)
    {
        if (_systemSuspended || !_layoutKnown) return;

        if (idObject == OBJID_WINDOW && idChild == 0 && hwnd != IntPtr.Zero)
        {
            ScheduleUnderlayRefresh();
            return;
        }

        if (idObject != OBJID_CURSOR || hwnd != IntPtr.Zero) return;
        if (!NativeMethods.GetCursorPos(out var p)) return;

        foreach (var band in _bands)
        {
            if (!CoverGeometry.Contains(band.Zone, p))
            {
                if (band.Level != 255) SetLevel(band, 255, "zone_exit");
                continue;
            }

            SetLevel(band, band.LevelAt(p), "zone_fade");
        }
    }

    private void SetLevel(CoverBand band, byte level, string reason)
    {
        if (level == band.Level) return;
        band.SetLevel(level);
        UpdateCover(band, reason);
    }
}
