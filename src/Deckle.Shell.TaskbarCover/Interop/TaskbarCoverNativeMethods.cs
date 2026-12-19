using System.Runtime.InteropServices;
using Deckle.Core;

namespace Deckle.Shell.TaskbarCover;

internal static class TaskbarCoverNativeMethods
{
    [StructLayout(LayoutKind.Sequential)]
    public struct MSG
    {
        public IntPtr hwnd;
        public uint   message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint   time;
        public POINT  pt;
    }

    public const uint WM_QUIT = 0x0012;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    public static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    public const uint WS_POPUP = 0x80000000;

    public const string PrimaryTaskbarClass   = "Shell_TrayWnd";
    public const string SecondaryTaskbarClass = "Shell_SecondaryTrayWnd";

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindowEx(IntPtr hWndParent, IntPtr hWndChildAfter, string lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    public const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint dwFlags);

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public uint cbSize;
        public NativeMethods.RECT rcMonitor;
        public NativeMethods.RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    public const int MDT_EFFECTIVE_DPI = 0;

    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    // SetWinEventHook callbacks need a message-pumping thread, UnhookWinEvent must run on it, and the delegate must be rooted.

    public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    public const int  OBJID_CURSOR                = -9;
    public const uint WINEVENT_OUTOFCONTEXT       = 0x0000;

    public delegate void WinEventProc(
        IntPtr hWinEventHook, uint evt, IntPtr hwnd,
        int idObject, int idChild, uint idEventThread, uint dwmsEventTime);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWinEventHook(
        uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventProc pfnWinEventProc,
        uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    public const uint WM_APP_FOREGROUND = 0x8000 + 1;

    public const uint WM_APP_APPROACH = 0x8000 + 2;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    public const uint WM_DESTROY       = 0x0002;
    public const uint WM_SETTINGCHANGE = 0x001A;
    public const uint WM_DISPLAYCHANGE = 0x007E;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint RegisterWindowMessage(string lpString);

    public const uint WM_POWERBROADCAST       = 0x0218;
    public const uint PBT_APMSUSPEND          = 0x0004;
    public const uint PBT_APMRESUMEAUTOMATIC  = 0x0012;

    public const uint WM_WTSSESSION_CHANGE  = 0x02B1;
    public const uint WTS_SESSION_LOCK      = 0x0007;
    public const uint WTS_SESSION_UNLOCK    = 0x0008;
    public const uint NOTIFY_FOR_THIS_SESSION = 0;

    [DllImport("wtsapi32.dll", SetLastError = true)]
    public static extern bool WTSRegisterSessionNotification(IntPtr hWnd, uint dwFlags);

    [DllImport("wtsapi32.dll")]
    public static extern bool WTSUnRegisterSessionNotification(IntPtr hWnd);

    public const int  OBJID_WINDOW  = 0;
    public const uint GW_HWNDNEXT   = 2;
    public const int  GWL_EXSTYLE   = -20;
    public const uint DWMWA_CLOAKED = 14;

    [DllImport("user32.dll")]
    public static extern IntPtr GetTopWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll")]
    public static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    public const int DWM_CLOAKED_SHELL = 0x2;

    public const int SW_HIDE   = 0;
    public const int SW_SHOWNA = 8;

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out int pvAttribute, int cbAttribute);

    public const uint DWMWA_EXTENDED_FRAME_BOUNDS = 9;

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, uint dwAttribute, out NativeMethods.RECT pvAttribute, int cbAttribute);

    public const uint EVENT_OBJECT_CLOAKED   = 0x8017;
    public const uint EVENT_OBJECT_UNCLOAKED = 0x8018;

    public const uint DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const uint DWMWCP_DONOTROUND              = 1;

    public const uint DWMWA_TRANSITIONS_FORCEDISABLED = 3;

    public const uint DWMWA_SYSTEMBACKDROP_TYPE = 38;

    public const uint GA_ROOT      = 2;
    public const uint GA_ROOTOWNER = 3;

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    public const string TaskViewClass = "XamlExplorerHostIslandWindow";
    // The z-order bands and GetWindowBand are undocumented; Alt+Tab's switcher sits in ZBID_SYSTEM_TOOLS.
    public const uint ZBID_SYSTEM_TOOLS = 16;

    [DllImport("user32.dll")]
    public static extern bool GetWindowBand(IntPtr hWnd, out uint pdwBand);

    public const uint WM_SHOWWINDOW = 0x0018;

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    // DWM system backdrop Acrylic turns solid when its window is inactive; the undocumented accent policy keeps its blur.

    public const int WCA_ACCENT_POLICY              = 19;
    public const int ACCENT_DISABLED                = 0;
    public const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
    public const int ACCENT_FLAG_GRADIENT_COLOR     = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct ACCENT_POLICY
    {
        public int  AccentState;
        public int  AccentFlags;
        public uint GradientColor;
        public int  AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWCOMPOSITIONATTRIBDATA
    {
        public int    Attrib;
        public IntPtr pvData;
        public int    cbData;
    }

    [DllImport("user32.dll")]
    public static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);

    public const int BLACK_BRUSH = 4;

    [DllImport("gdi32.dll")]
    public static extern IntPtr GetStockObject(int i);

    public const uint WM_ERASEBKGND = 0x0014;

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateSolidBrush(uint crColor);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    public static extern int FillRect(IntPtr hDC, ref NativeMethods.RECT lprc, IntPtr hbr);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hWnd, out NativeMethods.RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

    public const uint WM_TIMER = 0x0113;

    [DllImport("user32.dll")]
    public static extern UIntPtr SetTimer(IntPtr hWnd, UIntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

    [DllImport("user32.dll")]
    public static extern bool KillTimer(IntPtr hWnd, UIntPtr uIDEvent);

    public const uint WM_APP_UNDERLAY_FRAME = 0x8000 + 3;

    public const uint WM_APP_UNDERLAY_EDGE = 0x8000 + 4;

    [DllImport("dwmapi.dll")]
    public static extern int DwmFlush();
}
