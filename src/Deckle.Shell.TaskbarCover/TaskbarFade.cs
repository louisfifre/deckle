using System.Runtime.InteropServices;
using Deckle.Core;

namespace Deckle.Shell.TaskbarCover;

// Windows 11 honours WS_EX_LAYERED + LWA_ALPHA on Shell_TrayWnd from another process (build 26100); it stays until restored.
public static class TaskbarFade
{
    public const byte Opaque = 255;

    public const byte Floor = 1;

    public static byte AlphaFor(byte coverLevel) => (byte)Math.Max(Floor, Opaque - coverLevel);

    public static int Apply(IntPtr taskbar, byte alpha)
    {
        if (!TryReadExStyle(taskbar, out long exStyle, out int error)) return error;

        if ((exStyle & NativeMethods.WS_EX_LAYERED) == 0)
        {
            Marshal.SetLastPInvokeError(0);
            if (NativeMethods.SetWindowLongPtr(taskbar, NativeMethods.GWL_EXSTYLE,
                    (IntPtr)(exStyle | NativeMethods.WS_EX_LAYERED)) == IntPtr.Zero)
            {
                error = Marshal.GetLastPInvokeError();
                if (error != 0) return error;
            }
        }

        return NativeMethods.SetLayeredWindowAttributes(taskbar, 0, alpha, NativeMethods.LWA_ALPHA)
            ? 0
            : Marshal.GetLastPInvokeError();
    }

    // Explorer does not make the taskbar layered itself (ex style TOPMOST | TOOLWINDOW on build 26100).
    public static void Restore(IntPtr taskbar)
    {
        if (taskbar == IntPtr.Zero) return;
        if (!TryReadExStyle(taskbar, out long exStyle, out _)) return;
        if ((exStyle & NativeMethods.WS_EX_LAYERED) == 0) return;

        NativeMethods.SetLayeredWindowAttributes(taskbar, 0, Opaque, NativeMethods.LWA_ALPHA);
        NativeMethods.SetWindowLongPtr(taskbar, NativeMethods.GWL_EXSTYLE,
            (IntPtr)(exStyle & ~(long)NativeMethods.WS_EX_LAYERED));
    }

    private static bool TryReadExStyle(IntPtr hwnd, out long exStyle, out int error)
    {
        Marshal.SetLastPInvokeError(0);
        exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        error = exStyle == 0 ? Marshal.GetLastPInvokeError() : 0;
        return error == 0;
    }
}
