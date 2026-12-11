using Deckle.Browser;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private bool _resizingPanel;

    private void OnPanelGripPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!PanelGrip.CapturePointer(e.Pointer)) return;
        _resizingPanel = true;
        e.Handled = true;
    }

    private void OnPanelGripMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_resizingPanel) return;
        Nav.OpenPaneLength = PanelWidth.Clamp(e.GetCurrentPoint(Nav).Position.X);
        e.Handled = true;
    }

    private void OnPanelGripReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_resizingPanel) return;
        PanelGrip.ReleasePointerCapture(e.Pointer);
        EndPanelResize();
        e.Handled = true;
    }

    private void OnPanelGripCaptureLost(object sender, PointerRoutedEventArgs e) => EndPanelResize();

    private void EndPanelResize()
    {
        if (!_resizingPanel) return;
        _resizingPanel = false;
        KeepPanelWidth(Nav.OpenPaneLength);
    }

    private void KeepPanelWidth(double width)
    {
        using var gesture = new GestureScope(BrowserGesture.ResizePanel);
        _session.PanelWidth = width;
        Nav.OpenPaneLength = _session.PanelWidth;
        SaveSession();
    }

    private void ApplyPanelGrip() =>
        PanelGrip.Visibility = _pane.IsOpen && !_fullScreen && _app is null ? Visibility.Visible : Visibility.Collapsed;

    public double ResizePanelForReview(double width)
    {
        KeepPanelWidth(width);
        return Nav.OpenPaneLength;
    }

    public double PanelWidthForReview => Nav.OpenPaneLength;

    public bool PanelGripShownForReview => PanelGrip.Visibility == Visibility.Visible;
}
