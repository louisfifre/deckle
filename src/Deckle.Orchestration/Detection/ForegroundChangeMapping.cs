using Deckle.Shell.Foreground;

namespace Deckle.Orchestration;

internal static class ForegroundChangeMapping
{
    internal static bool IsNews(ForegroundChange? previous, ForegroundState next)
    {
        if (next.Hwnd == IntPtr.Zero || next.ProcessId == 0) return false;
        return previous is null
            || previous.WindowHandle != next.Hwnd
            || previous.ProcessId != (int)next.ProcessId
            || previous.IsFullscreen != next.IsFullscreen
            || !string.Equals(previous.MonitorDeviceName, NullIfEmpty(next.MonitorDeviceName), StringComparison.Ordinal);
    }

    internal static ForegroundChange ToChange(ForegroundState state, string? executablePath) => new(
        WindowHandle: state.Hwnd,
        ProcessId: (int)state.ProcessId,
        ProcessName: NullIfEmpty(state.ProcessName),
        ExecutablePath: NullIfEmpty(executablePath),
        IsFullscreen: state.IsFullscreen,
        MonitorDeviceName: NullIfEmpty(state.MonitorDeviceName));

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
