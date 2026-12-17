using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Hud;

internal static class SurfacePlacementProbe
{
    public static void Emit(string surface, IntPtr hwnd, Windows.Graphics.RectInt32 work)
    {
        if (!DeckleHudSource.Log.IsHudDetailEnabled((EventKeywords)Keywords.Windowing)) return;

        var monitor = MonitorRect(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST));
        NativeMethods.GetWindowRect(hwnd, out var window);

        var bar = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>() };
        bool barKnown = SHAppBarMessage(ABM_GETTASKBARPOS, ref bar) != UIntPtr.Zero;
        var state = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>() };
        bool autohide = ((ulong)SHAppBarMessage(ABM_GETSTATE, ref state) & ABS_AUTOHIDE) != 0;
        string edge = !barKnown ? "None" : bar.uEdge switch
        {
            0 => "Left",
            1 => "Top",
            2 => "Right",
            _ => "Bottom",
        };
        var barRect = barKnown ? bar.rc : default;

        IntPtr foreground = NativeMethods.GetForegroundWindow();
        var bounds = Bounds(foreground);

        DeckleHudSource.Log.SurfacePlacement(
            surface,
            monitor.left, monitor.top, monitor.right, monitor.bottom,
            work.X, work.Y, work.X + work.Width, work.Y + work.Height,
            window.left, window.top, window.right, window.bottom,
            edge, barRect.left, barRect.top, barRect.right, barRect.bottom,
            autohide,
            TopmostReassert.ProcessName(foreground), TopmostReassert.ClassName(foreground),
            FullscreenStage(foreground, bounds),
            bounds.left, bounds.top, bounds.right, bounds.bottom,
            TopmostReassert.IsTopmost(hwnd));
    }

    private static NativeMethods.RECT MonitorRect(IntPtr monitor)
    {
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info) ? info.rcMonitor : default;
    }

    private static NativeMethods.RECT Bounds(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return default;
        if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out NativeMethods.RECT r, Marshal.SizeOf<NativeMethods.RECT>()) == 0)
            return r;
        return NativeMethods.GetWindowRect(hwnd, out r) ? r : default;
    }

    // Mirrors Deckle.Shell.Foreground's FullscreenStage, which this module does not reference.
    private static string FullscreenStage(IntPtr hwnd, NativeMethods.RECT bounds)
    {
        if (SHQueryUserNotificationState(out int quns) == 0 && quns is QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE)
            return "NotificationState";
        if (hwnd == IntPtr.Zero || IsDesktop(hwnd) || !NativeMethods.IsWindowVisible(hwnd)) return "None";
        if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return "None";
        var monitor = MonitorRect(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST));
        bool covers = bounds.left <= monitor.left && bounds.top <= monitor.top
                      && bounds.right >= monitor.right && bounds.bottom >= monitor.bottom;
        return covers ? "Geometry" : "None";
    }

    private static bool IsDesktop(IntPtr hwnd)
        => hwnd == GetShellWindow() || hwnd == GetDesktopWindow() || TopmostReassert.ClassName(hwnd) == "WorkerW";

    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const uint ABM_GETSTATE = 4;
    private const uint ABM_GETTASKBARPOS = 5;
    private const ulong ABS_AUTOHIDE = 1;
    private const uint DWMWA_EXTENDED_FRAME_BOUNDS = 9;
    private const uint DWMWA_CLOAKED = 14;
    private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
    private const int QUNS_PRESENTATION_MODE = 4;

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public NativeMethods.RECT rc;
        public IntPtr lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public uint cbSize;
        public NativeMethods.RECT rcMonitor;
        public NativeMethods.RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("shell32.dll")]
    private static extern UIntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int pquns);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out NativeMethods.RECT pvAttribute, int cbAttribute);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out int pvAttribute, int cbAttribute);
}
