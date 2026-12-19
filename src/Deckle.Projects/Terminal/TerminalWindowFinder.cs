using System.Runtime.InteropServices;
using System.Text;

namespace Deckle.Projects;

public sealed record TopWindow(nint Handle, string Title);

public interface IWindowSystem
{
    IReadOnlyList<TopWindow> TopWindows();

    bool IsMinimized(nint handle);

    void Restore(nint handle);

    bool BringToFront(nint handle);
}

public sealed class TerminalWindowFinder(IWindowSystem windows)
{
    public TerminalWindowFinder() : this(new User32WindowSystem()) { }

    public bool Exists(string title)
    {
        string wanted = WindowsTerminalLauncher.TitleText(title);
        return windows.TopWindows().Any(w => string.Equals(w.Title, wanted, StringComparison.Ordinal));
    }

    public IReadOnlySet<string> ExistingAmong(IEnumerable<string> titles)
    {
        HashSet<string> present = [.. windows.TopWindows().Select(w => w.Title)];
        return titles.Where(t => present.Contains(WindowsTerminalLauncher.TitleText(t))).ToHashSet(StringComparer.Ordinal);
    }

    public bool Show(string title)
    {
        string wanted = WindowsTerminalLauncher.TitleText(title);
        TopWindow? match = windows.TopWindows().FirstOrDefault(w => string.Equals(w.Title, wanted, StringComparison.Ordinal));
        if (match is null) return false;

        if (windows.IsMinimized(match.Handle)) windows.Restore(match.Handle);
        return windows.BringToFront(match.Handle);
    }
}

internal sealed class User32WindowSystem : IWindowSystem
{
    private const int SwRestore = 9;

    public IReadOnlyList<TopWindow> TopWindows()
    {
        var found = new List<TopWindow>();
        EnumWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle)) return true;
            int length = GetWindowTextLengthW(handle);
            if (length <= 0) return true;

            var text = new StringBuilder(length + 1);
            if (GetWindowTextW(handle, text, text.Capacity) > 0) found.Add(new TopWindow(handle, text.ToString()));
            return true;
        }, 0);
        return found;
    }

    public bool IsMinimized(nint handle) => IsIconic(handle);

    public void Restore(nint handle) => ShowWindow(handle, SwRestore);

    // Windows lets only the process the person is using (or the last-input one) take the foreground, and answers false to others.
    public bool BringToFront(nint handle)
    {
        if (SetForegroundWindow(handle)) return true;

        nint foreground = GetForegroundWindow();
        uint foregroundThread = foreground == 0 ? 0 : GetWindowThreadProcessId(foreground, out _);
        uint thisThread = GetCurrentThreadId();
        bool attached = foregroundThread != 0 && foregroundThread != thisThread && AttachThreadInput(thisThread, foregroundThread, true);
        try
        {
            BringWindowToTop(handle);
            return SetForegroundWindow(handle);
        }
        finally
        {
            if (attached) AttachThreadInput(thisThread, foregroundThread, false);
        }
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint hwnd, int command);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetWindowTextLengthW(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(uint attachThread, uint toThread, [MarshalAs(UnmanagedType.Bool)] bool attach);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BringWindowToTop(nint hwnd);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(nint hwnd, StringBuilder text, int maxCount);
}
