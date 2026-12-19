using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Input;

namespace Deckle.Input;

public sealed class MouseInjector
{
    private double _fractionX;
    private double _fractionY;
    private bool _pressed;
    private POINT? _pressOrigin;
    private POINT? _pressPoint;

    public bool IsPressed => _pressed;

    public int LastError { get; private set; }

    public void MarkPressOrigin()
    {
        _fractionX = 0;
        _fractionY = 0;
        _pressOrigin = NativeMethods.GetCursorPos(out POINT origin) ? origin : null;
    }

    public void ClearPressOrigin() => _pressOrigin = null;

    public bool PressPrimary()
    {
        if (_pressed) return true;

        POINT? origin = _pressOrigin;
        _pressOrigin = null;

        if (origin is POINT o && NativeMethods.GetCursorPos(out POINT current))
        {
            _pressPoint = o;
            return PressAt(o, current);
        }

        _fractionX = 0;
        _fractionY = 0;
        _pressPoint = NativeMethods.GetCursorPos(out POINT here) ? here : null;
        bool ok = Send(SendInputInterop.MOUSEEVENTF_LEFTDOWN, 0, 0);
        if (ok) _pressed = true;
        return ok;
    }

    public bool ReleasePrimary()
    {
        _pressOrigin = null;
        _pressPoint = null;
        if (!_pressed) return true;
        _pressed = false;
        return Send(SendInputInterop.MOUSEEVENTF_LEFTUP, 0, 0);
    }

    public bool ReleasePrimaryAtPress()
    {
        POINT? point = _pressPoint;
        if (!_pressed || point is not POINT p) return ReleasePrimary();

        _pressOrigin = null;
        _pressPoint = null;
        _pressed = false;
        _fractionX = 0;
        _fractionY = 0;

        var batch = new[]
        {
            AbsoluteMove(p),
            Input(SendInputInterop.MOUSEEVENTF_LEFTUP, 0, 0),
        };
        uint sent = SendInputInterop.SendInput(
            (uint)batch.Length, batch, Marshal.SizeOf<SendInputInterop.MOUSE_INPUT>());
        if (sent == batch.Length)
        {
            LastError = 0;
            return true;
        }

        LastError = Marshal.GetLastWin32Error();
        return Send(SendInputInterop.MOUSEEVENTF_LEFTUP, 0, 0);
    }

    public bool MoveRelative(double dx, double dy)
    {
        _fractionX += dx;
        _fractionY += dy;

        int wholeX = (int)Math.Truncate(_fractionX);
        int wholeY = (int)Math.Truncate(_fractionY);
        if (wholeX == 0 && wholeY == 0) return true;

        _fractionX -= wholeX;
        _fractionY -= wholeY;
        return Send(SendInputInterop.MOUSEEVENTF_MOVE, wholeX, wholeY);
    }

    private bool PressAt(POINT origin, POINT current)
    {
        var batch = new[]
        {
            AbsoluteMove(origin),
            Input(SendInputInterop.MOUSEEVENTF_LEFTDOWN, 0, 0),
            AbsoluteMove(current),
        };

        uint sent = SendInputInterop.SendInput(
            (uint)batch.Length, batch, Marshal.SizeOf<SendInputInterop.MOUSE_INPUT>());

        if (sent >= 2) _pressed = true;
        if (sent == batch.Length)
        {
            LastError = 0;
            return true;
        }

        LastError = Marshal.GetLastWin32Error();
        return false;
    }

    private static SendInputInterop.MOUSE_INPUT AbsoluteMove(POINT point)
    {
        int left   = SendInputInterop.GetSystemMetrics(SendInputInterop.SM_XVIRTUALSCREEN);
        int top    = SendInputInterop.GetSystemMetrics(SendInputInterop.SM_YVIRTUALSCREEN);
        int width  = SendInputInterop.GetSystemMetrics(SendInputInterop.SM_CXVIRTUALSCREEN);
        int height = SendInputInterop.GetSystemMetrics(SendInputInterop.SM_CYVIRTUALSCREEN);

        int x = (int)Math.Round((point.X - left) * 65535.0 / Math.Max(1, width - 1));
        int y = (int)Math.Round((point.Y - top) * 65535.0 / Math.Max(1, height - 1));

        return Input(
            SendInputInterop.MOUSEEVENTF_MOVE
                | SendInputInterop.MOUSEEVENTF_ABSOLUTE
                | SendInputInterop.MOUSEEVENTF_VIRTUALDESK,
            x, y);
    }

    private static SendInputInterop.MOUSE_INPUT Input(uint flags, int dx, int dy) => new()
    {
        type           = SendInputInterop.INPUT_MOUSE,
        mi_dx          = dx,
        mi_dy          = dy,
        mi_dwFlags     = flags,
        mi_dwExtraInfo = SendInputInterop.InjectionTag,
    };

    private bool Send(uint flags, int dx, int dy)
    {
        var input = new[] { Input(flags, dx, dy) };

        uint sent = SendInputInterop.SendInput(
            1, input, Marshal.SizeOf<SendInputInterop.MOUSE_INPUT>());
        if (sent == 1)
        {
            LastError = 0;
            return true;
        }

        LastError = Marshal.GetLastWin32Error();
        return false;
    }
}
