using Deckle.Core;

namespace Deckle.Shell.Foreground;

public enum FullscreenStage
{
    None,
    NotificationState,
    Geometry,
}

public sealed record ForegroundState(
    IntPtr Hwnd, uint ProcessId, string ProcessName,
    IntPtr Monitor, NativeMethods.RECT MonitorRect, NativeMethods.RECT WorkRect,
    FullscreenStage Fullscreen)
{
    public bool IsFullscreen => Fullscreen != FullscreenStage.None;

    public string MonitorDeviceName { get; init; } = "";

    public static readonly ForegroundState None =
        new(IntPtr.Zero, 0, "", IntPtr.Zero, default, default, FullscreenStage.None);
}
