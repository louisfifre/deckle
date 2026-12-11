using System.Runtime.InteropServices;

namespace Deckle.Viewer.App;

// The few Win32 calls the viewer makes that Deckle.Core's NativeMethods does
// not hold: where the pointer's display is, the system's own window move, and
// the shell's « Open with » box.
internal static partial class Win32
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenAsInfo
    {
        public string File;
        public string? Class;
        public int Flags;
    }

    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;
    private const uint WmNcLButtonDown = 0x00A1;
    private const int HtCaption = 2;
    private const int OaifAllowRegistration = 0x1;
    private const int OaifExec = 0x4;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromPoint(Point point, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [LibraryImport("shcore.dll")]
    private static partial int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseCapture();

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint hwnd, uint msg, nint wParam, nint lParam);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHOpenWithDialog(nint parent, ref OpenAsInfo info);

    // The work area of the display under the pointer, in physical pixels, and
    // that display's scale: where a picture opened from Explorer will show.
    public static (Rect Work, double Scale) PointerDisplay()
    {
        GetCursorPos(out Point p);
        nint monitor = MonitorFromPoint(p, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfoW(monitor, ref info);
        double scale = GetDpiForMonitor(monitor, MdtEffectiveDpi, out uint dpi, out _) == 0 ? dpi / 96.0 : 1.0;
        return (info.Work, scale);
    }

    // Hands the press to the system as a press on a title bar, so the window
    // moves the way every window of Windows moves, snapping included.
    public static void StartWindowMove(nint hwnd)
    {
        ReleaseCapture();
        SendMessage(hwnd, WmNcLButtonDown, HtCaption, 0);
    }

    public static void OpenWith(nint hwnd, string path)
    {
        var info = new OpenAsInfo { File = path, Class = null, Flags = OaifExec | OaifAllowRegistration };
        SHOpenWithDialog(hwnd, ref info);
    }
}
