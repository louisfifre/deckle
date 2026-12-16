using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// While the page has focus, WebView2 keys go to its own Chrome_WidgetWin_0 input window, not to the window's XAML
internal static class EngineZoomKeys
{
    private const string EngineInputClass = "Chrome_WidgetWin_0";
    private const int GWLP_WNDPROC = -4;
    private const uint WM_KILLFOCUS = 0x0008, WM_NCDESTROY = 0x0082;
    private const uint WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_CHAR = 0x0102, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    private const int VK_CONTROL = 0x11, VK_MENU = 0x12, VK_SHIFT = 0x10, VK_PRIOR = 0x21, VK_NEXT = 0x22;

    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static readonly WndProc Proc = OnMessage;
    private static readonly IntPtr ProcAddress = Marshal.GetFunctionPointerForDelegate(Proc);

    private static readonly Dictionary<IntPtr, (IntPtr Original, Func<CoreWebView2?> Core, Action<char> Typed, Func<KeyGesture, bool> Shortcut)> Hooked = [];

    private static CoreWebView2? _armed;

    public static void HookAll(IntPtr topLevel, Func<CoreWebView2?> core, Action<char> typed, Func<KeyGesture, bool> shortcut)
    {
        EnumChildWindows(topLevel, (hwnd, _) =>
        {
            if (!Hooked.ContainsKey(hwnd) && IsEngineInput(hwnd))
            {
                IntPtr original = SetWindowLongPtr(hwnd, GWLP_WNDPROC, ProcAddress);
                if (original != IntPtr.Zero) Hooked[hwnd] = (original, core, typed, shortcut);
            }
            return true;
        }, IntPtr.Zero);
    }

    public static int HookedCount => Hooked.Count;

    private static bool IsEngineInput(IntPtr hwnd)
    {
        if (GetWindowThreadProcessId(hwnd, out _) != GetCurrentThreadId()) return false;
        var name = new StringBuilder(64);
        return GetClassName(hwnd, name, name.Capacity) > 0 && name.ToString() == EngineInputClass;
    }

    private static IntPtr OnMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (!Hooked.TryGetValue(hwnd, out var hook)) return DefWindowProc(hwnd, msg, wParam, lParam);
        int key = (int)wParam;

        if (msg == WM_KEYDOWN && key is VK_PRIOR or VK_NEXT && Down(VK_CONTROL) && Down(VK_SHIFT) && !Down(VK_MENU)
            && hook.Shortcut(new KeyGesture(key == VK_PRIOR ? "PageUp" : "PageDown", Ctrl: true, Shift: true)))
            return IntPtr.Zero;

        if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
        {
            bool zoom = ZoomKeys.IsZoomChord(key, ctrl: Down(VK_CONTROL), alt: msg == WM_SYSKEYDOWN || Down(VK_MENU));
            if (zoom && _armed is null && hook.Core() is { } core && Set(core, true)) _armed = core;
            else if (!zoom && key is not (VK_CONTROL or 0xA2 or 0xA3)) Disarm();
        }

        IntPtr result = CallWindowProc(hook.Original, hwnd, msg, wParam, lParam);

        if (msg == WM_CHAR && TypeToFind.IsTyping(ctrl: Down(VK_CONTROL), alt: Down(VK_MENU)) && TypeToFind.CanStart((char)key))
            hook.Typed((char)key);

        if ((msg is WM_KEYUP or WM_SYSKEYUP && (ZoomKeys.VirtualKeys.Contains(key) || key is VK_CONTROL or 0xA2 or 0xA3))
            || msg == WM_KILLFOCUS)
            Disarm();
        if (msg == WM_NCDESTROY)
        {
            SetWindowLongPtr(hwnd, GWLP_WNDPROC, hook.Original);
            Hooked.Remove(hwnd);
        }
        return result;
    }

    private static void Disarm()
    {
        if (_armed is { } core) Set(core, false);
        _armed = null;
    }

    private static bool Set(CoreWebView2 core, bool on)
    {
        try
        {
            core.Settings.AreBrowserAcceleratorKeysEnabled = on;
            return true;
        }
        catch (Exception ex) when (ex is COMException or ObjectDisposedException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool Down(int key) => GetKeyState(key) < 0;

    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")] private static extern IntPtr CallWindowProc(IntPtr proc, IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] private static extern IntPtr DefWindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern short GetKeyState(int key);
}
