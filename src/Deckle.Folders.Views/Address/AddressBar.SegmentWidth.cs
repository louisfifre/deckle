using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

internal sealed partial class AddressBar
{
    private const double SegmentRoomReserved = 6 + 28 + 2 + 28 + 16;
    private const double FoldButtonWidth = 32;
    private const double SegmentNameMinWidth = 24;

    private readonly HashSet<TextBlock> _crumbNames = [];
    private double _crumbNameMaxWidth = double.PositiveInfinity;

    private void OnSegmentsModeSizeChanged(object sender, SizeChangedEventArgs e) => FitSegmentNames();

    private void OnDrivePrefixSizeChanged(object sender, SizeChangedEventArgs e) => FitSegmentNames();

    private void FitSegmentNames()
    {
        double prefix = DrivePrefix.Visibility == Visibility.Visible
            ? DrivePrefix.ActualWidth + DrivePrefix.Margin.Left + DrivePrefix.Margin.Right
            : 0;
        double reserved = SegmentRoomReserved + prefix + (_place?.Segments.Count > 1 ? FoldButtonWidth : 0);
        _crumbNameMaxWidth = Math.Max(SegmentNameMinWidth, SegmentsMode.ActualWidth - reserved);
        foreach (TextBlock name in _crumbNames) name.MaxWidth = _crumbNameMaxWidth;
    }

    private void OnCrumbNameLoaded(object sender, RoutedEventArgs e)
    {
        var name = (TextBlock)sender;
        _crumbNames.Add(name);
        name.MaxWidth = _crumbNameMaxWidth;
    }

    private void OnCrumbNameUnloaded(object sender, RoutedEventArgs e) => _crumbNames.Remove((TextBlock)sender);

    private void OnCrumbNameTrimmedChanged(TextBlock sender, IsTextTrimmedChangedEventArgs args) =>
        ToolTipService.SetToolTip(sender, sender.IsTextTrimmed ? sender.Text : null);

    public bool HasTrimmedSegment => _crumbNames.Any(n => n.IsTextTrimmed);

    public bool ShowsLastSegment
    {
        get
        {
            if (_place is null || _place.Segments.Count == 0 || _mode != AddressMode.Full) return false;
            string last = _place.Segments[^1].Name;
            double trailingLeft = TrailingHost.TransformToVisual(Frame).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
            foreach (TextBlock name in _crumbNames)
            {
                if (name.Text != last || name.ActualWidth <= 0) continue;
                Windows.Foundation.Rect r = name.TransformToVisual(Frame).TransformBounds(new Windows.Foundation.Rect(0, 0, name.ActualWidth, name.ActualHeight));
                if (r.Left < trailingLeft - 8) return true;
            }
            return false;
        }
    }
}
