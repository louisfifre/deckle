using Deckle.Core;

namespace Deckle.Shell.TaskbarCover;

internal sealed class CoverBand
{
    public int Index { get; }

    public CoverBand(int index)
    {
        Index = index;
    }

    public bool Placed { get; private set; }
    public IntPtr Taskbar { get; private set; }
    public TaskbarEdge Edge { get; private set; }
    public NativeMethods.RECT Rect { get; private set; }
    public NativeMethods.RECT Zone { get; private set; }
    public IntPtr Monitor { get; private set; }
    public NativeMethods.RECT MonitorRect { get; private set; }
    public double DpiScale { get; private set; } = 1.0;
    public int ApproachDip { get; private set; }

    public bool PlacementDiffers(TaskbarPlacement p, int approachDip)
        => !Placed
        || p.Taskbar != Taskbar
        || p.Edge != Edge || approachDip != ApproachDip || p.DpiScale != DpiScale
        || p.Rect.left != Rect.left || p.Rect.top != Rect.top
        || p.Rect.right != Rect.right || p.Rect.bottom != Rect.bottom
        || p.MonitorRect.left != MonitorRect.left || p.MonitorRect.top != MonitorRect.top
        || p.MonitorRect.right != MonitorRect.right || p.MonitorRect.bottom != MonitorRect.bottom;

    public void Place(TaskbarPlacement p, int approachDip)
    {
        Placed   = true;
        Taskbar  = p.Taskbar;
        Edge     = p.Edge;
        Rect     = p.Rect;
        Monitor  = p.Monitor;
        MonitorRect = p.MonitorRect;
        DpiScale = p.DpiScale;
        ApproachDip = approachDip;
        Zone     = CoverGeometry.ApproachZone(Rect, Edge, approachDip, DpiScale, MonitorRect);
    }

    public byte Level { get; private set; }

    public byte LevelAt(POINT p) =>
        (byte)Math.Round(CoverGeometry.Opacity(Rect, Edge, p, ApproachDip, DpiScale, MonitorRect) * 255);

    public void SetLevel(byte level) => Level = level;

    public bool AppSuppressed { get; set; }
    public bool TaskbarFocused { get; set; }

    public TaskbarUnderlay? Underlay { get; set; }

    public Deckle.Vision.WindowEdgeReader? EdgeReader { get; set; }
    public IntPtr EdgeReaderApp { get; set; }
    public int EdgeReaderGeneration { get; set; }
    public UnderlayDecisionKey? LoggedDecision { get; set; }
    public UnderlayEdgeLook? LoggedEdge { get; set; }

    public byte TaskbarAlpha { get; private set; } = TaskbarFade.Opaque;

    public bool Faded => TaskbarAlpha != TaskbarFade.Opaque;

    public int ApplyTaskbarAlpha(byte alpha)
    {
        if (alpha == TaskbarAlpha) return 0;

        if (alpha == TaskbarFade.Opaque)
        {
            TaskbarFade.Restore(Taskbar);
            TaskbarAlpha = alpha;
            return 0;
        }

        int error = TaskbarFade.Apply(Taskbar, alpha);
        if (error == 0) TaskbarAlpha = alpha;
        return error;
    }
}
