using System.Runtime.InteropServices;
using Deckle.Core;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

internal static class TaskbarLocator
{
    public static List<TaskbarPlacement> Locate()
    {
        var placements = new List<TaskbarPlacement>();

        IntPtr primary = FindWindowEx(IntPtr.Zero, IntPtr.Zero, PrimaryTaskbarClass, null);
        if (primary == IntPtr.Zero || !TryDescribe(primary, out var primaryPlacement))
            return placements;
        placements.Add(primaryPlacement);

        var secondaries = new List<TaskbarPlacement>();
        for (IntPtr taskbar = FindWindowEx(IntPtr.Zero, IntPtr.Zero, SecondaryTaskbarClass, null);
             taskbar != IntPtr.Zero;
             taskbar = FindWindowEx(IntPtr.Zero, taskbar, SecondaryTaskbarClass, null))
        {
            if (!IsWindowVisible(taskbar)) continue;
            if (TryDescribe(taskbar, out var placement)) secondaries.Add(placement);
        }
        secondaries.Sort(TaskbarPlacement.CompareDesktopOrder);
        placements.AddRange(secondaries);

        return placements;
    }

    private static bool TryDescribe(IntPtr taskbar, out TaskbarPlacement placement)
    {
        placement = default;

        if (!NativeMethods.GetWindowRect(taskbar, out var rect)) return false;

        IntPtr monitor = MonitorFromWindow(taskbar, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return false;

        placement = new TaskbarPlacement(
            taskbar, rect, CoverGeometry.EdgeOf(rect, info.rcMonitor), monitor, DpiScaleOf(monitor))
        {
            MonitorRect = info.rcMonitor,
        };
        return true;
    }

    private static double DpiScaleOf(IntPtr monitor)
    {
        if (GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out uint dpiX, out _) != 0 || dpiX == 0)
            return 1.0;
        return Dpi.ScaleOf(dpiX);
    }
}
