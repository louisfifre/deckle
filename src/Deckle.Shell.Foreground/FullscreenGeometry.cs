using Deckle.Core;

namespace Deckle.Shell.Foreground;

public static class FullscreenGeometry
{
    public static bool ReadsAsFullscreen(bool drawn, NativeMethods.RECT bounds, NativeMethods.RECT monitor) =>
        drawn && CoversMonitor(bounds, monitor);

    public static bool CoversMonitor(NativeMethods.RECT bounds, NativeMethods.RECT monitor) =>
        bounds.left <= monitor.left && bounds.top <= monitor.top
        && bounds.right >= monitor.right && bounds.bottom >= monitor.bottom;
}
