using System.Runtime.InteropServices;

namespace Deckle.Input;

public static class SendInputInterop
{
    public const uint INPUT_MOUSE = 0;

    public const uint MOUSEEVENTF_MOVE     = 0x0001;
    public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP   = 0x0004;
    public const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
    public const uint MOUSEEVENTF_ABSOLUTE    = 0x8000;

    public const int SM_XVIRTUALSCREEN  = 76;
    public const int SM_YVIRTUALSCREEN  = 77;
    public const int SM_CXVIRTUALSCREEN = 78;
    public const int SM_CYVIRTUALSCREEN = 79;

    public static readonly IntPtr InjectionTag = new(0x00DECC1E);

    [StructLayout(LayoutKind.Explicit)]
    public struct MOUSE_INPUT
    {
        [FieldOffset(0)]  public uint   type;
        [FieldOffset(8)]  public int    mi_dx;
        [FieldOffset(12)] public int    mi_dy;
        [FieldOffset(16)] public uint   mi_mouseData;
        [FieldOffset(20)] public uint   mi_dwFlags;
        [FieldOffset(24)] public uint   mi_time;
        [FieldOffset(32)] public IntPtr mi_dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, MOUSE_INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);
}
