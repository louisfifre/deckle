using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── The zoom keys, given to the engine ─────────────────────────────────────
//
// Ctrl+Plus, Ctrl+Minus and Ctrl+0 are the engine's own zoom, the one Ctrl+wheel
// runs: its steps, its reset. The engine's shortcuts are off (WebViewSettings),
// because they would also bring Ctrl+S, F7 and the rest; and the WinUI control
// exposes neither a zoom factor nor the controller that holds one.
//
// The keys never reach the window's XAML while the page has the focus: they go
// to the engine's input window, which the engine creates in this process, on
// the interface thread (a "Chrome_WidgetWin_0" under the window). So the window
// subclasses that input window and, for a zoom key only, turns the engine's
// shortcuts on before the key passes, and off again at its release, at the next
// other key, or when the focus leaves. The page still receives the key first,
// as in Edge: a page that keeps Ctrl+Plus for itself still can.
//
// The same input window also tells the window of each character typed in the
// page (WM_CHAR, without Ctrl or Alt, or with both: AltGr), after the page has received it: the
// window then asks the page whether it went to no field (TypeToFind).
//
// The engine keeps Ctrl with PageUp and PageDown for itself, its accelerator
// keys off or not, and never hands them to the window: Ctrl+Shift+PageUp and
// PageDown, which move the tab, are taken here before the engine sees them.
internal static class EngineZoomKeys
{
    private const string EngineInputClass = "Chrome_WidgetWin_0";
    private const int GWLP_WNDPROC = -4;
    private const uint WM_KILLFOCUS = 0x0008, WM_NCDESTROY = 0x0082;
    private const uint WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_CHAR = 0x0102, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    private const int VK_CONTROL = 0x11, VK_MENU = 0x12, VK_SHIFT = 0x10, VK_PRIOR = 0x21, VK_NEXT = 0x22;

    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    // One procedure for every hooked window, kept alive here: the system holds
    // only its address.
    private static readonly WndProc Proc = OnMessage;
    private static readonly IntPtr ProcAddress = Marshal.GetFunctionPointerForDelegate(Proc);

    // Each hooked input window: its own procedure, how to reach the core of the
    // page it serves (the shown one: only a shown page has the keyboard), and
    // what its window does with a character typed in the page.
    private static readonly Dictionary<IntPtr, (IntPtr Original, Func<CoreWebView2?> Core, Action<char> Typed, Func<KeyGesture, bool> Shortcut)> Hooked = [];

    // The core whose shortcuts a zoom key turned on, until they go off again.
    private static CoreWebView2? _armed;

    /// <summary>Hooks every engine input window under a top-level window that is
    /// not hooked yet. Called on the interface thread after a page's core is made.</summary>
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

    /// <summary>How many input windows are hooked now: what a walk reads.</summary>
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

        // The window says whether it took the key; a taken key never reaches the engine.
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

    // A core closed with its tab refuses the call: nothing is left to change.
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
