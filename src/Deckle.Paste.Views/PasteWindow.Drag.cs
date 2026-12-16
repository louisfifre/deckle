using System.Runtime.InteropServices;
using Deckle.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Paste.Views;

// A HTCAPTION move loop started in a XAML pointer handler misses the release; a Caption region is non-client.
public sealed partial class PasteWindow
{
    private const int SM_CXDRAG = 68;
    private const int SM_CYDRAG = 69;

    private readonly WindowDragGesture _drag = new();

    private void AttachDrag()
    {
        RootGrid.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnSurfacePressed), true);
        RootGrid.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnSurfaceMoved), true);
        RootGrid.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnSurfaceReleased), true);
        RootGrid.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnSurfaceReleased), true);
        RootGrid.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnSurfaceCaptureLost), true);
    }

    private void OnSurfacePressed(object sender, PointerRoutedEventArgs e)
    {
        _drag.End();
        if (KeepsItsOwnPress(e.OriginalSource as DependencyObject)) return;

        if (e.Pointer.PointerDeviceType is not (PointerDeviceType.Mouse or PointerDeviceType.Pen)) return;
        if (!e.GetCurrentPoint(RootGrid).Properties.IsLeftButtonPressed) return;

        if (!NativeMethods.GetCursorPos(out POINT cursor)) return;
        var place = AppWindow.Position;
        _drag.Press(cursor.X, cursor.Y, place.X, place.Y);
        PasteZone.Focus(FocusState.Pointer);
    }

    private void OnSurfaceMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!NativeMethods.GetCursorPos(out POINT cursor)) return;

        uint dpi = NativeMethods.GetDpiForWindow(_hwnd);
        bool wasMoving = _drag.IsMoving;
        if (!_drag.TryMove(
                cursor.X, cursor.Y,
                GetSystemMetricsForDpi(SM_CXDRAG, dpi), GetSystemMetricsForDpi(SM_CYDRAG, dpi),
                out int x, out int y)) return;

        if (!wasMoving) RootGrid.CapturePointer(e.Pointer);
        AppWindow.Move(new Windows.Graphics.PointInt32(x, y));
    }

    private void OnSurfaceReleased(object sender, PointerRoutedEventArgs e)
    {
        bool wasMoving = _drag.IsMoving;
        _drag.End();
        if (wasMoving) RootGrid.ReleasePointerCapture(e.Pointer);
    }

    private void OnSurfaceCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (_drag.IsMoving && !ReferenceEquals(e.OriginalSource, RootGrid)) return;
        _drag.End();
    }

    private bool KeepsItsOwnPress(DependencyObject? element)
    {
        for (DependencyObject? node = element; node is not null && !ReferenceEquals(node, RootGrid);
             node = VisualTreeHelper.GetParent(node))
        {
            if (node is ButtonBase or ScrollBar) return true;
        }
        return false;
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int nIndex, uint dpi);
}
