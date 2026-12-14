using Deckle.Core;

namespace Deckle.Hud;

// Puts a visible HUD surface back among the topmost windows; TopmostGuard calls it.
internal static class TopmostReassert
{
    internal static void Apply(IntPtr hwnd)
    {
        if (!NativeMethods.IsWindowVisible(hwnd)) return;
        NativeMethods.SetWindowPos(
            hwnd, NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOACTIVATE);
    }
}
