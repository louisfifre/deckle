using Deckle.Core;

namespace Deckle.Shell.TaskbarCover;

public enum TaskbarEdge
{
    Left   = 0,
    Top    = 1,
    Right  = 2,
    Bottom = 3,
}

public static class CoverGeometry
{
    public static int ApproachSpan(int approachDip, double dpiScale)
        => Dpi.ToPixels(approachDip, dpiScale);

    public static int ApproachSpan(
        int approachDip, double dpiScale, NativeMethods.RECT monitor, TaskbarEdge edge)
        => Math.Min(ApproachSpan(approachDip, dpiScale), MaxApproachSpan(monitor, edge));

    public static int MaxApproachSpan(NativeMethods.RECT monitor, TaskbarEdge edge)
        => (edge is TaskbarEdge.Left or TaskbarEdge.Right
            ? monitor.right - monitor.left
            : monitor.bottom - monitor.top) / 2;

    public static int MaxApproachDip(NativeMethods.RECT monitor, TaskbarEdge edge, double dpiScale)
        => dpiScale > 0 ? (int)Math.Floor(MaxApproachSpan(monitor, edge) / dpiScale) : 0;

    public static int Thickness(NativeMethods.RECT band, TaskbarEdge edge)
        => edge is TaskbarEdge.Left or TaskbarEdge.Right
            ? band.right - band.left
            : band.bottom - band.top;

    public static TaskbarEdge EdgeOf(NativeMethods.RECT taskbar, NativeMethods.RECT monitor)
    {
        int width  = taskbar.right - taskbar.left;
        int height = taskbar.bottom - taskbar.top;

        if (width >= height)
            return Math.Abs(taskbar.top - monitor.top) <= Math.Abs(monitor.bottom - taskbar.bottom)
                ? TaskbarEdge.Top : TaskbarEdge.Bottom;

        return Math.Abs(taskbar.left - monitor.left) <= Math.Abs(monitor.right - taskbar.right)
            ? TaskbarEdge.Left : TaskbarEdge.Right;
    }

    public static NativeMethods.RECT ApproachZone(
        NativeMethods.RECT band, TaskbarEdge edge, int approachDip, double dpiScale,
        NativeMethods.RECT monitor)
    {
        int depth = Thickness(band, edge) + ApproachSpan(approachDip, dpiScale, monitor, edge);
        return edge switch
        {
            TaskbarEdge.Left   => new() { left = band.left,           top = band.top,            right = band.left + depth, bottom = band.bottom },
            TaskbarEdge.Right  => new() { left = band.right - depth,  top = band.top,            right = band.right,        bottom = band.bottom },
            TaskbarEdge.Top    => new() { left = band.left,           top = band.top,            right = band.right,        bottom = band.top + depth },
            _                  => new() { left = band.left,           top = band.bottom - depth, right = band.right,        bottom = band.bottom },
        };
    }

    public static int DistanceToBand(NativeMethods.RECT band, TaskbarEdge edge, POINT p)
    {
        int d = edge switch
        {
            TaskbarEdge.Left   => p.X - band.right,
            TaskbarEdge.Right  => band.left - 1 - p.X,
            TaskbarEdge.Top    => p.Y - band.bottom,
            _                  => band.top - 1 - p.Y,
        };
        return d < 0 ? 0 : d;
    }

    public static double Opacity(
        NativeMethods.RECT band, TaskbarEdge edge, POINT p, int approachDip, double dpiScale,
        NativeMethods.RECT monitor)
    {
        if (!Contains(ApproachZone(band, edge, approachDip, dpiScale, monitor), p)) return 1.0;

        int span = ApproachSpan(approachDip, dpiScale, monitor, edge);
        if (span <= 0) return 1.0;

        double t = (double)DistanceToBand(band, edge, p) / span;
        if (t < 0.0) t = 0.0;
        if (t > 1.0) t = 1.0;
        return t * t * (3.0 - 2.0 * t);
    }

    public static bool Contains(NativeMethods.RECT r, POINT p)
        => p.X >= r.left && p.X < r.right && p.Y >= r.top && p.Y < r.bottom;
}
