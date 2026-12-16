using System.Runtime.InteropServices;

namespace Deckle.Input;

public static class RawInputInterop
{
    public const ushort UsagePageDigitizer = 0x0D;
    public const ushort UsageTouchpad      = 0x05;

    public const ushort UsagePageGeneric = 0x01;
    public const ushort UsageKeyboard    = 0x06;
    public const ushort UsageMouse       = 0x02;

    // WM_INPUT_DEVICE_CHANGE needs the standard WM_INPUT read: a range-filtered PeekMessage loop (GetRawInputBuffer) never drains it.
    public const uint RIDEV_DEVNOTIFY = 0x00002000;
    public const uint RIDEV_REMOVE    = 0x00000001;

    public const uint WM_INPUT_DEVICE_CHANGE = 0x00FE;
    public const int  GIDC_ARRIVAL = 1;
    public const int  GIDC_REMOVAL = 2;

    public const uint RIM_TYPEMOUSE    = 0;
    public const uint RIM_TYPEKEYBOARD = 1;
    public const uint RIM_TYPEHID      = 2;

    // RAWKEYBOARD offsets: MakeCode +0, Flags +2, VKey +6, Message +8, ExtraInformation +12, from the struct start.
    public const int KeyboardMakeCodeOffset  = 0;
    public const int KeyboardFlagsOffset     = 2;
    public const int KeyboardVKeyOffset      = 6;
    public const int KeyboardExtraInfoOffset = 12;

    public const ushort RI_KEY_BREAK = 1;
    public const ushort RI_KEY_E0    = 2;

    public const ushort VKEY_OVERRUN = 0xFF;

    // RAWMOUSE offsets: usFlags +0, usButtonFlags +4 (2 bytes of padding), usButtonData +6, from the struct start.
    public const int MouseButtonFlagsOffset = 4;
    public const int MouseButtonDataOffset  = 6;

    public const ushort RI_MOUSE_LEFT_BUTTON_DOWN   = 0x0001;
    public const ushort RI_MOUSE_RIGHT_BUTTON_DOWN  = 0x0004;
    public const ushort RI_MOUSE_MIDDLE_BUTTON_DOWN = 0x0010;
    public const ushort RI_MOUSE_BUTTON_4_DOWN      = 0x0040;
    public const ushort RI_MOUSE_BUTTON_5_DOWN      = 0x0100;
    public const ushort RI_MOUSE_WHEEL              = 0x0400;
    public const ushort RI_MOUSE_HWHEEL             = 0x0800;
    public const ushort RI_MOUSE_ANY_BUTTON_DOWN =
        RI_MOUSE_LEFT_BUTTON_DOWN | RI_MOUSE_RIGHT_BUTTON_DOWN |
        RI_MOUSE_MIDDLE_BUTTON_DOWN | RI_MOUSE_BUTTON_4_DOWN | RI_MOUSE_BUTTON_5_DOWN;

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTDEVICELIST
    {
        public IntPtr hDevice;
        public uint   dwType;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetRawInputDeviceList(
        [Out] RAWINPUTDEVICELIST[]? pRawInputDeviceList,
        ref uint puiNumDevices,
        uint cbSize);

    public const uint RIDI_PREPARSEDDATA = 0x20000005;
    public const uint RIDI_DEVICENAME    = 0x20000007;
    public const uint RIDI_DEVICEINFO    = 0x2000000B;

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "GetRawInputDeviceInfoW")]
    public static extern uint GetRawInputDeviceInfo(
        IntPtr hDevice,
        uint uiCommand,
        IntPtr pData,
        ref uint pcbSize);

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "GetRawInputDeviceInfoW")]
    public static extern uint GetRawInputDeviceInfo(
        IntPtr hDevice,
        uint uiCommand,
        ref RID_DEVICE_INFO pData,
        ref uint pcbSize);

    [StructLayout(LayoutKind.Sequential)]
    public struct RID_DEVICE_INFO
    {
        public uint cbSize;
        public uint dwType;
        public RID_DEVICE_INFO_HID hid;
        public uint _pad0;
        public uint _pad1;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RID_DEVICE_INFO_HID
    {
        public uint   dwVendorId;
        public uint   dwProductId;
        public uint   dwVersionNumber;
        public ushort usUsagePage;
        public ushort usUsage;
    }

    public const uint RID_INPUT = 0x10000003;

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTHEADER
    {
        public uint   dwType;
        public uint   dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWHID
    {
        public uint dwSizeHid;
        public uint dwCount;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetRawInputData(
        IntPtr hRawInput,
        uint uiCommand,
        IntPtr pData,
        ref uint pcbSize,
        uint cbSizeHeader);

    public const uint WM_QUIT = 0x0012;
    public const uint WM_TIMER = 0x0113;

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG
    {
        public IntPtr hwnd;
        public uint   message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint   time;
        public int    ptX;
        public int    ptY;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    public static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    public static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    public static extern int GetMessageTime();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern nuint SetTimer(
        IntPtr window,
        nuint timerId,
        uint intervalMs,
        IntPtr callback);

    [DllImport("user32.dll")]
    public static extern bool KillTimer(IntPtr window, nuint timerId);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();
}
