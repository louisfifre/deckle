using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Deckle.Core;

public static partial class NativeMethods
{
    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    public const uint WM_INPUT       = 0x00FF;
    // RIDEV_INPUTSINK delivers WM_INPUT even when the target window has no focus.
    public const uint RIDEV_INPUTSINK = 0x00000100;
    public const uint RIDEV_REMOVE    = 0x00000001;

    // Returning 0 from WM_NCCALCSIZE with wParam=TRUE keeps rgrc[0], so Windows paints no non-client area whatever the style bits.
    public const uint WM_NCCALCSIZE  = 0x0083;

    // WM_DPICHANGED carries the new DPI in LOWORD(wParam), scale = DPI / 96; it is the only event that invalidates a cached scale.
    public const uint WM_DPICHANGED  = 0x02E0;

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterRawInputDevices(
        RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

}
