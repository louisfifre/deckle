using System.Runtime.InteropServices;

namespace Deckle.Browser.App;

internal static class EngineKeys
{
    private const uint WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_CHAR = 0x0102, WM_MOUSEWHEEL = 0x020A;
    private const int VK_CONTROL = 0x11, VK_LCONTROL = 0xA2, VK_SHIFT = 0x10, VK_LSHIFT = 0xA0;
    private const int MK_CONTROL = 0x0008, WHEEL_DELTA = 120;

    public static bool PressWithCtrl(int virtualKey)
    {
        IntPtr focus = GetFocus();
        if (focus == IntPtr.Zero) return false;
        byte[] state = new byte[256];
        GetKeyboardState(state);
        byte[] held = (byte[])state.Clone();
        held[VK_CONTROL] = 0x80;
        held[VK_LCONTROL] = 0x80;
        SetKeyboardState(held);
        try
        {
            uint scan = MapVirtualKey((uint)virtualKey, 0);
            SendMessage(focus, WM_KEYDOWN, virtualKey, (IntPtr)(1 | (scan << 16)));
            SendMessage(focus, WM_KEYUP, virtualKey, (IntPtr)(1 | (scan << 16) | (1u << 30) | (1u << 31)));
        }
        finally
        {
            SetKeyboardState(state);
        }
        return true;
    }

    public static bool PressWithCtrlShift(int virtualKey)
    {
        IntPtr focus = GetFocus();
        if (focus == IntPtr.Zero) return false;
        byte[] state = new byte[256];
        GetKeyboardState(state);
        byte[] held = (byte[])state.Clone();
        held[VK_CONTROL] = 0x80;
        held[VK_LCONTROL] = 0x80;
        held[0x10] = 0x80;
        held[0xA0] = 0x80;
        SetKeyboardState(held);
        try
        {
            uint scan = MapVirtualKey((uint)virtualKey, 0);
            SendMessage(focus, WM_KEYDOWN, virtualKey, (IntPtr)(1 | (scan << 16)));
            SendMessage(focus, WM_KEYUP, virtualKey, (IntPtr)(1 | (scan << 16) | (1u << 30) | (1u << 31)));
        }
        finally
        {
            SetKeyboardState(state);
        }
        return true;
    }

    public static bool Press(int virtualKey, bool shift = false)
    {
        IntPtr focus = GetFocus();
        if (focus == IntPtr.Zero) return false;
        byte[] state = new byte[256];
        GetKeyboardState(state);
        byte[] held = (byte[])state.Clone();
        held[VK_SHIFT] = held[VK_LSHIFT] = (byte)(shift ? 0x80 : 0);
        SetKeyboardState(held);
        try
        {
            uint scan = MapVirtualKey((uint)virtualKey, 0);
            SendMessage(focus, WM_KEYDOWN, virtualKey, (IntPtr)(1 | (scan << 16)));
            SendMessage(focus, WM_KEYUP, virtualKey, (IntPtr)(1 | (scan << 16) | (1u << 30) | (1u << 31)));
        }
        finally
        {
            SetKeyboardState(state);
        }
        return true;
    }

    public static bool Type(char c)
    {
        IntPtr focus = GetFocus();
        if (focus == IntPtr.Zero) return false;
        int virtualKey = VkKeyScan(c) & 0xFF;
        uint scan = MapVirtualKey((uint)virtualKey, 0);
        SendMessage(focus, WM_KEYDOWN, virtualKey, (IntPtr)(1 | (scan << 16)));
        SendMessage(focus, WM_CHAR, (IntPtr)c, (IntPtr)(1 | (scan << 16)));
        SendMessage(focus, WM_KEYUP, virtualKey, (IntPtr)(1 | (scan << 16) | (1u << 30) | (1u << 31)));
        return true;
    }

    public static bool WheelWithCtrl(int notches)
    {
        IntPtr focus = GetFocus();
        if (focus == IntPtr.Zero) return false;
        var point = new POINT { X = 100, Y = 100 };
        ClientToScreen(focus, ref point);
        SendMessage(focus, WM_MOUSEWHEEL, (IntPtr)(((notches * WHEEL_DELTA) << 16) | MK_CONTROL),
            (IntPtr)((point.Y << 16) | (point.X & 0xFFFF)));
        return true;
    }

    public static bool FocusIsEngineInput()
    {
        IntPtr focus = GetFocus();
        if (focus == IntPtr.Zero) return false;
        var name = new System.Text.StringBuilder(256);
        return GetClassName(focus, name, name.Capacity) > 0 && name.ToString() == "Chrome_WidgetWin_0";
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [DllImport("user32.dll")] private static extern IntPtr GetFocus();
    [DllImport("user32.dll")] private static extern bool GetKeyboardState(byte[] state);
    [DllImport("user32.dll")] private static extern bool SetKeyboardState(byte[] state);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern short VkKeyScan(char c);
    [DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);
}
