namespace Deckle.Hud;

public readonly record struct WindowAbove(IntPtr Hwnd, bool Topmost);

// Win32 keeps every non-topmost window below the topmost ones, yet WinUI 3
// creates its InputSiteWindowClass window, still hidden, above them, and the
// app's window then lands in that slot, above a visible HUD surface. Only such
// a window calls for a reassert: a topmost window above is the band's order.
public static class TopmostIntrusion
{
    public static IntPtr FindIntruder(IEnumerable<WindowAbove> windowsAbove)
    {
        foreach (var window in windowsAbove)
            if (!window.Topmost) return window.Hwnd;
        return IntPtr.Zero;
    }
}
