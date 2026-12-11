using Deckle.Core;

namespace Deckle.Shell.TaskbarCover;

public readonly record struct TaskbarPlacement(
    IntPtr Taskbar,
    NativeMethods.RECT Rect,
    TaskbarEdge Edge,
    IntPtr Monitor,
    double DpiScale)
{
    public NativeMethods.RECT MonitorRect { get; init; }

    public static int CompareDesktopOrder(TaskbarPlacement a, TaskbarPlacement b)
    {
        int byTop = a.Rect.top.CompareTo(b.Rect.top);
        return byTop != 0 ? byTop : a.Rect.left.CompareTo(b.Rect.left);
    }
}
