using Deckle.Browser;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Browser.Views;

// ─── Browser window: the open panel's width ──────────────────────────────────
//
// The person drags the panel's right edge (PanelResizeGrip); the control's
// OpenPaneLength follows the pointer live, within PanelWidth's bounds, and the
// width is kept in the session when the drag ends (not at each move: the
// session file is written once). The rail and full screen have no grip.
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
        // The pane starts at the control's left edge: the pointer's x there is the width.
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

    // What the end of a drag does: the width within the bounds, on the control
    // and in the session, written now.
    private void KeepPanelWidth(double width)
    {
        using var gesture = new GestureScope(BrowserGesture.ResizePanel);
        _session.PanelWidth = width;
        Nav.OpenPaneLength = _session.PanelWidth;
        SaveSession();
    }

    // The grip belongs to the open pane of a window with a panel.
    private void ApplyPanelGrip() =>
        PanelGrip.Visibility = _pane.IsOpen && !_fullScreen && _app is null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Sets the width as the end of a drag does, and returns the width
    /// the panel took (the bounds applied). Not a pointer drag: no pointer is moved.</summary>
    public double ResizePanelForReview(double width)
    {
        KeepPanelWidth(width);
        return Nav.OpenPaneLength;
    }

    /// <summary>The control's open pane width now.</summary>
    public double PanelWidthForReview => Nav.OpenPaneLength;

    /// <summary>Whether the width grip shows.</summary>
    public bool PanelGripShownForReview => PanelGrip.Visibility == Visibility.Visible;
}
