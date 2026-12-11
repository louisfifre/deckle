using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Viewer.Geometry;
using Windows.Graphics;

namespace Deckle.Viewer.App;

// A window resized by its edges keeps the picture's shape, so that no band
// ever shows beside the picture: WM_SIZING's rectangle is corrected before
// the system applies it.
internal sealed partial class ViewerWindow
{
    private const uint WmSizing = 0x0214;
    private NativeMethods.SubclassProc? _sizingProc;

    private void KeepShapeOnResize()
    {
        _sizingProc = OnWindowMessage;
        NativeMethods.SetWindowSubclass(_hwnd, _sizingProc, 1, 0);
        Closed += (_, _) => NativeMethods.RemoveWindowSubclass(_hwnd, _sizingProc, 1);
    }

    private nint OnWindowMessage(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nint data)
    {
        if (msg == WmSizing && _shown is not null && !_fullScreen)
        {
            var r = Marshal.PtrToStructure<Win32.Rect>(lParam);
            SizeInt32 outer = AppWindow.Size, client = AppWindow.ClientSize;
            int extraW = outer.Width - client.Width, extraH = outer.Height - client.Height;
            int edge = (int)wParam;
            SizingEdge sizing = edge switch
            {
                1 => SizingEdge.Left,
                2 => SizingEdge.Right,
                3 => SizingEdge.Top,
                6 => SizingEdge.Bottom,
                _ => SizingEdge.Corner,
            };
            double ratio = _shown.FullWidth / (double)_shown.FullHeight;
            (int w, int h) = WindowFit.KeepShape(r.Right - r.Left - extraW, r.Bottom - r.Top - extraH, ratio, sizing);
            w += extraW;
            h += extraH;
            // The edges the person holds move; the opposite ones stay.
            if (edge is 1 or 4 or 7) r.Left = r.Right - w; else r.Right = r.Left + w;
            if (edge is 3 or 4 or 5) r.Top = r.Bottom - h; else r.Bottom = r.Top + h;
            Marshal.StructureToPtr(r, lParam, false);
            return 1;
        }
        return NativeMethods.DefSubclassProc(hwnd, msg, wParam, lParam);
    }
}
