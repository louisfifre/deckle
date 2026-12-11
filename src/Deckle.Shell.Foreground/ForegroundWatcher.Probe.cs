using System.IO;
using System.Runtime.InteropServices;
using Deckle.Core;
using static Deckle.Shell.Foreground.ForegroundNativeMethods;

namespace Deckle.Shell.Foreground;

public sealed partial class ForegroundWatcher
{
    private static ForegroundState ProbeWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return ForegroundState.None;

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint processId);
        var identity = ForegroundState.None with
        {
            Hwnd = hwnd,
            ProcessId = processId,
            ProcessName = ProcessNameOf(processId),
        };
        return ProbePlacement(identity);
    }

    private static ForegroundState ProbePlacement(ForegroundState state)
    {
        IntPtr monitor = MonitorFromWindow(state.Hwnd, MONITOR_DEFAULTTONEAREST);
        var mi = new MONITORINFOEX { cbSize = (uint)Marshal.SizeOf<MONITORINFOEX>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref mi))
        {
            monitor = IntPtr.Zero;
            mi = default;
        }

        return state with
        {
            Monitor = monitor,
            MonitorDeviceName = mi.szDevice ?? "",
            MonitorRect = mi.rcMonitor,
            WorkRect = mi.rcWork,
            Fullscreen = FullscreenStageOf(state.Hwnd, monitor, mi.rcMonitor),
        };
    }

    private static FullscreenStage FullscreenStageOf(IntPtr hwnd, IntPtr monitor, NativeMethods.RECT monitorRect)
    {
        if (SHQueryUserNotificationState(out int quns) == 0
            && FullscreenNotificationState.ReadsAsFullscreen(quns))
        {
            return FullscreenStage.NotificationState;
        }

        if (monitor != IntPtr.Zero && !IsDesktopWindow(hwnd)
            && DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS,
                   out NativeMethods.RECT bounds, (uint)Marshal.SizeOf<NativeMethods.RECT>()) == 0
            && FullscreenGeometry.ReadsAsFullscreen(IsDrawn(hwnd), bounds, monitorRect))
        {
            return FullscreenStage.Geometry;
        }

        return FullscreenStage.None;
    }

    // The DWM cloak attribute exists only on DWM-composed windows; a failed query means not cloaked.
    private static bool IsDrawn(IntPtr hwnd)
    {
        if (!IsWindowVisible(hwnd)) return false;
        return DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) != 0
            || cloaked == 0;
    }

    private static bool IsDesktopWindow(IntPtr hwnd)
    {
        if (hwnd == GetShellWindow() || hwnd == GetDesktopWindow()) return true;

        var cls = new System.Text.StringBuilder(16);
        return NativeMethods.GetClassName(hwnd, cls, cls.Capacity) > 0
            && cls.ToString() == "WorkerW";
    }

    private static string ProcessNameOf(uint processId)
    {
        if (processId == 0) return "";

        IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process == IntPtr.Zero) return "";
        try
        {
            var buffer = new char[1024];
            uint size = (uint)buffer.Length;
            if (!QueryFullProcessImageName(process, 0, buffer, ref size)) return "";
            return Path.GetFileNameWithoutExtension(new string(buffer, 0, (int)size));
        }
        finally
        {
            CloseHandle(process);
        }
    }
}
