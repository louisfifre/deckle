using System.Numerics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;

namespace Deckle.Viewer.App;

// The mouse, the trackpad and the keys.
//
// A mouse's wheel and a trackpad that is not driven as a touch surface reach
// the window by the same wheel messages. They are told apart the way the
// system sends them: Ctrl is a pinch (or Ctrl with the wheel), a whole notch of
// 120 is a mouse's wheel, and anything else, a sideways move or a fraction of a
// notch, is two fingers moving on a trackpad.
internal sealed partial class ViewerWindow
{
    // One notch of the wheel zooms by this much.
    private const double ZoomStep = 1.25;
    private const int Notch = 120;

    private bool _panning;
    private Point _panFrom;

    private void WireInput()
    {
        _root.PointerWheelChanged += OnWheel;
        _root.PointerPressed += OnPressed;
        _root.PointerMoved += OnMoved;
        _root.PointerReleased += (_, e) => EndPan(e);
        _root.PointerCaptureLost += (_, _) => _panning = false;
        _root.PreviewKeyDown += OnKey;
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        PointerPoint point = e.GetCurrentPoint(_scroll);
        int delta = point.Properties.MouseWheelDelta;
        bool sideways = point.Properties.IsHorizontalMouseWheel;
        bool ctrl = (e.KeyModifiers & VirtualKeyModifiers.Control) != 0;
        e.Handled = true;
        if (_shown is null || delta == 0) return;
        if (ctrl || (!sideways && delta % Notch == 0))
        {
            ZoomAt(Math.Pow(ZoomStep, delta / (double)Notch), point.Position);
        }
        else if (sideways)
        {
            _scroll.ScrollBy(delta, 0, new ScrollingScrollOptions(ScrollingAnimationMode.Disabled));
        }
        else
        {
            _scroll.ScrollBy(0, -delta, new ScrollingScrollOptions(ScrollingAnimationMode.Disabled));
        }
    }

    private void ZoomAt(double factor, Point at)
    {
        float target = (float)Math.Clamp(_scroll.ZoomFactor * factor, _scroll.MinZoomFactor, _scroll.MaxZoomFactor);
        _scroll.ZoomTo(target, new Vector2((float)at.X, (float)at.Y), new ScrollingZoomOptions(ScrollingAnimationMode.Disabled));
    }

    private void ZoomCentre(double factor) =>
        ZoomAt(factor, new Point(_scroll.ViewportWidth / 2, _scroll.ViewportHeight / 2));

    private void Fit() => _scroll.ZoomTo(1, null, new ScrollingZoomOptions(ScrollingAnimationMode.Disabled));

    // Whether the picture is larger than the window, so that a drag moves it.
    private bool CanPan => _scroll.ScrollableWidth > 0.5 || _scroll.ScrollableHeight > 0.5;

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        PointerPoint point = e.GetCurrentPoint(_root);
        if (point.Properties.IsRightButtonPressed)
        {
            ShowMenu(point.Position);
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;
        if (CanPan)
        {
            _panning = true;
            _panFrom = point.Position;
            _root.CapturePointer(e.Pointer);
        }
        else if (!_fullScreen)
        {
            Win32.StartWindowMove(_hwnd);
        }
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_panning) return;
        Point p = e.GetCurrentPoint(_root).Position;
        _scroll.ScrollBy(_panFrom.X - p.X, _panFrom.Y - p.Y, new ScrollingScrollOptions(ScrollingAnimationMode.Disabled));
        _panFrom = p;
    }

    private void EndPan(PointerRoutedEventArgs e)
    {
        if (!_panning) return;
        _panning = false;
        _root.ReleasePointerCapture(e.Pointer);
    }

    private void OnKey(object sender, KeyRoutedEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case VirtualKey.Left: Step(-1); break;
            case VirtualKey.Right: Step(1); break;
            case VirtualKey.M: ShowMenu(null); break;
            case VirtualKey.F:
            case VirtualKey.F11: ToggleFullScreen(); break;
            case VirtualKey.O: OpenWith(); break;
            case VirtualKey.Add:
            case (VirtualKey)0xBB: ZoomCentre(ZoomStep); break; // VK_OEM_PLUS
            case VirtualKey.Subtract:
            case (VirtualKey)0xBD: ZoomCentre(1 / ZoomStep); break; // VK_OEM_MINUS
            case VirtualKey.Number0:
            case VirtualKey.NumberPad0: Fit(); break;
            case VirtualKey.Escape:
                if (_fullScreen) ToggleFullScreen();
                else Close();
                break;
            default: e.Handled = false; break;
        }
    }

    private void OpenWith()
    {
        if (_path is not null) Win32.OpenWith(_hwnd, _path);
    }
}
