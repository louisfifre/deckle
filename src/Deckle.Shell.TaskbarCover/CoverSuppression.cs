using Deckle.Shell.Foreground;

namespace Deckle.Shell.TaskbarCover;

public static class CoverSuppression
{
    public static bool Applies(ForegroundState state, IntPtr bandMonitor)
        => state.IsFullscreen && state.Monitor == bandMonitor;

    public static bool TaskbarFocused(ForegroundState state, IntPtr bandTaskbar)
        => bandTaskbar != IntPtr.Zero && state.Hwnd == bandTaskbar;
}
