namespace Deckle.Shell.TaskbarCover;

internal readonly record struct ZOrderCandidate(IntPtr Hwnd, string Skip, bool Zoomed, bool Activates, bool Covers);

internal readonly record struct MaximizedScan(IntPtr App, string Reject);

internal static class MaximizedAppScan
{
    public const string NotVisible = "not_visible";
    public const string Topmost = "topmost";
    public const string Cloaked = "cloaked";
    public const string OtherMonitor = "other_monitor";
    public const string Fullscreen = "fullscreen";
    public const string CoversMonitor = "covers_monitor";
    public const string NotMaximized = "not_maximized";
    public const string BelowMaximized = "below_maximized";
    public const string BelowFullscreen = "below_fullscreen";
    public const string NotFound = "not_found";
    public const string NotScanned = "not_scanned";

    public static MaximizedScan Scan(IEnumerable<ZOrderCandidate> windows, IntPtr focus)
    {
        string? reject = null;
        foreach (var w in windows)
        {
            bool isFocus = w.Hwnd == focus;
            if (w.Skip.Length > 0)
            {
                if (isFocus) reject = w.Skip;
                continue;
            }
            if (w.Zoomed)
            {
                return w.Covers
                    ? new MaximizedScan(IntPtr.Zero, isFocus ? Fullscreen : reject ?? BelowFullscreen)
                    : new MaximizedScan(w.Hwnd, isFocus ? "" : reject ?? BelowMaximized);
            }
            if (w.Activates && w.Covers)
                return new MaximizedScan(IntPtr.Zero, isFocus ? CoversMonitor : reject ?? BelowFullscreen);
            if (isFocus) reject = NotMaximized;
        }
        return new MaximizedScan(IntPtr.Zero, reject ?? NotFound);
    }
}
