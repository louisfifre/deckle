namespace Deckle.Hud;

public readonly record struct WindowAbove(IntPtr Hwnd, bool Topmost);

// WinUI 3 creates a hidden InputSiteWindowClass window above the topmost band: only a non-topmost window above calls for a reassert.
public static class TopmostIntrusion
{
    public static IntPtr FindIntruder(IEnumerable<WindowAbove> windowsAbove)
    {
        foreach (var window in windowsAbove)
            if (!window.Topmost) return window.Hwnd;
        return IntPtr.Zero;
    }
}
