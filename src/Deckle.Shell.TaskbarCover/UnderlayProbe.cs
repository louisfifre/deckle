using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Deckle.Core;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

internal readonly record struct UnderlayDecisionKey(
    bool LayoutKnown, bool SystemSuspended, bool AppSuppressed, bool TaskView,
    IntPtr Foreground, bool ForegroundMaximized, NativeMethods.RECT Monitor,
    IntPtr Found, string Reject);

internal readonly record struct UnderlayEdgeLook(bool Varied, bool Blur);

internal static class UnderlayProbe
{
    public static string ProcessName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return "";
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return "";
        }
    }

    public static string ClassName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return "";
        var name = new StringBuilder(256);
        GetClassName(hwnd, name, name.Capacity);
        return name.ToString();
    }

    public static NativeMethods.RECT Bounds(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return default;
        if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out NativeMethods.RECT r, Marshal.SizeOf<NativeMethods.RECT>()) == 0)
            return r;
        return NativeMethods.GetWindowRect(hwnd, out r) ? r : default;
    }

    public static string Hex(uint colorRef)
        => $"#{colorRef & 0xFF:X2}{colorRef >> 8 & 0xFF:X2}{colorRef >> 16 & 0xFF:X2}";
}
