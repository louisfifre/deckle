using System.Globalization;
using Deckle.Catalog;
using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using Deckle.Localization;

namespace Deckle.Shell.TaskbarCover;

public sealed partial class ApproachPreview : UserControl
{
    private const string Library = "Deckle.Shell.TaskbarCover";

    private const double LimitThickness = 2;

    private TaskbarPlacement? _placement;
    private int _approachDip = ApproachDistance.DefaultDip;

    public ApproachPreview() => InitializeComponent();

    public int ApproachDistanceDip
    {
        get => _approachDip;
        set
        {
            value = ApproachDistance.Clamp(value);
            if (value == _approachDip) return;
            _approachDip = value;
            ShowReach();
            Layout();
        }
    }

    public void Refresh()
    {
        List<TaskbarPlacement> placements = TaskbarLocator.Locate();
        _placement = placements.Count > 0 ? placements[0] : null;
        Block.IsLive = _placement is not null;
        ShowDisplay();
        ShowReach();
        Layout();
    }

    private void StageRoot_SizeChanged(object sender, SizeChangedEventArgs e) => Layout();

    private void ShowDisplay()
    {
        if (_placement is not { } p) { DisplayReadout.Value = null; return; }
        NativeMethods.RECT monitor = p.MonitorRect;
        DisplayReadout.Value = Format("TaskbarCoverApproachPreview_Display_Format",
            monitor.right - monitor.left,
            monitor.bottom - monitor.top,
            (int)Math.Round(p.DpiScale * 100));
    }

    private void ShowReach()
    {
        if (_placement is not { } p) { ReachReadout.Value = null; return; }
        ReachReadout.Value = Format("TaskbarCoverApproachPreview_Reach_Format",
            CoverGeometry.ApproachSpan(_approachDip, p.DpiScale, p.MonitorRect, p.Edge));
    }

    private void Layout()
    {
        if (_placement is not { } p) return;

        NativeMethods.RECT monitor = p.MonitorRect;
        double monitorWidth  = monitor.right - monitor.left;
        double monitorHeight = monitor.bottom - monitor.top;
        double roomWidth  = StageRoot.ActualWidth;
        double roomHeight = StageRoot.ActualHeight;
        if (monitorWidth <= 0 || monitorHeight <= 0 || roomWidth <= 0 || roomHeight <= 0) return;

        double scale = Math.Min(roomWidth / monitorWidth, roomHeight / monitorHeight);
        double stageWidth  = Math.Round(monitorWidth * scale);
        double stageHeight = Math.Round(monitorHeight * scale);
        Stage.Width  = stageWidth;
        Stage.Height = stageHeight;
        Place(ScreenShape, 0, 0, stageWidth, stageHeight);

        var zone    = OnStage(ClipTo(CoverGeometry.ApproachZone(p.Rect, p.Edge, _approachDip, p.DpiScale, monitor), monitor), monitor, scale);
        var taskbar = OnStage(ClipTo(p.Rect, monitor), monitor, scale);

        Place(ZoneShape, zone.Left, zone.Top, zone.Right - zone.Left, zone.Bottom - zone.Top);
        Place(TaskbarShape, taskbar.Left, taskbar.Top, taskbar.Right - taskbar.Left, taskbar.Bottom - taskbar.Top);

        double width  = zone.Right - zone.Left;
        double height = zone.Bottom - zone.Top;
        switch (p.Edge)
        {
            case TaskbarEdge.Left:
                Place(ZoneLimitShape, zone.Right - LimitThickness, zone.Top, LimitThickness, height);
                break;
            case TaskbarEdge.Right:
                Place(ZoneLimitShape, zone.Left, zone.Top, LimitThickness, height);
                break;
            case TaskbarEdge.Top:
                Place(ZoneLimitShape, zone.Left, zone.Bottom - LimitThickness, width, LimitThickness);
                break;
            default:
                Place(ZoneLimitShape, zone.Left, zone.Top, width, LimitThickness);
                break;
        }
    }

    private static NativeMethods.RECT ClipTo(NativeMethods.RECT r, NativeMethods.RECT bounds) => new()
    {
        left   = Math.Clamp(r.left,   bounds.left, bounds.right),
        top    = Math.Clamp(r.top,    bounds.top,  bounds.bottom),
        right  = Math.Clamp(r.right,  bounds.left, bounds.right),
        bottom = Math.Clamp(r.bottom, bounds.top,  bounds.bottom),
    };

    private static (double Left, double Top, double Right, double Bottom) OnStage(
        NativeMethods.RECT r, NativeMethods.RECT monitor, double scale) =>
        (Math.Round((r.left   - monitor.left) * scale),
         Math.Round((r.top    - monitor.top)  * scale),
         Math.Round((r.right  - monitor.left) * scale),
         Math.Round((r.bottom - monitor.top)  * scale));

    private static void Place(Rectangle shape, double left, double top, double width, double height)
    {
        Canvas.SetLeft(shape, left);
        Canvas.SetTop(shape, top);
        shape.Width  = Math.Max(0, width);
        shape.Height = Math.Max(0, height);
    }

    private static string Format(string key, params object[] args)
        => string.Format(CultureInfo.CurrentCulture, Loc.GetFrom(Library, key), args);
}
