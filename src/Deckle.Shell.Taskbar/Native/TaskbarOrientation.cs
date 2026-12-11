using static Deckle.Shell.Taskbar.TaskbarNativeMethods;

namespace Deckle.Shell.Taskbar;

internal static class TaskbarOrientation
{
    private const string PrimaryTaskbarClass = "Shell_TrayWnd";

    public static bool IsVertical()
    {
        nint taskbar = FindWindow(PrimaryTaskbarClass, null);
        if (taskbar == 0 || !GetWindowRect(taskbar, out WindowRect rect)) return false;
        return rect.right - rect.left < rect.bottom - rect.top;
    }
}
