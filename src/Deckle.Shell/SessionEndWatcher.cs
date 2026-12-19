using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Shell;

// WM_QUERYENDSESSION and WM_ENDSESSION are broadcast to top-level windows only, never to message-only windows.
public sealed class SessionEndWatcher : IDisposable
{
    private const string ClassName = "WhispSessionEndWatcher";

    private readonly Action _flushSinks;
    private readonly IntPtr _hInstance;
    private readonly ushort _classAtom;
    private readonly IntPtr _hwnd;

    // Keep the delegate in a field: the GC would collect it while native code holds the function pointer.
    private readonly NativeMethods.WndProc _wndProcDelegate;

    private bool _disposed;

    public SessionEndWatcher(Action flushSinks)
    {
        ArgumentNullException.ThrowIfNull(flushSinks);
        _flushSinks = flushSinks;

        _hInstance = NativeMethods.GetModuleHandle(null);
        if (_hInstance == IntPtr.Zero)
            throw new InvalidOperationException(
                $"GetModuleHandle failed (Win32 err {Marshal.GetLastWin32Error()})");

        _wndProcDelegate = WndProc;

        var wc = new WNDCLASSEX
        {
            cbSize        = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc   = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
            hInstance     = _hInstance,
            lpszClassName = ClassName,
        };

        _classAtom = NativeMethods.RegisterClassEx(ref wc);
        if (_classAtom == 0)
            throw new InvalidOperationException(
                $"RegisterClassEx('{ClassName}') failed (Win32 err {Marshal.GetLastWin32Error()})");

        _hwnd = NativeMethods.CreateWindowEx(
            dwExStyle:    NativeMethods.WS_EX_TOOLWINDOW,
            lpClassName:  ClassName,
            lpWindowName: null,
            dwStyle:      NativeMethods.WS_POPUP,
            x: 0, y: 0, nWidth: 0, nHeight: 0,
            hWndParent:   IntPtr.Zero,
            hMenu:        IntPtr.Zero,
            hInstance:    _hInstance,
            lpParam:      IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();
            NativeMethods.UnregisterClass(ClassName, _hInstance);
            throw new InvalidOperationException(
                $"CreateWindowEx('{ClassName}') failed (Win32 err {error})");
        }
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        SessionEndSignal signal = SessionEndSignal.Read(msg, unchecked((nuint)(nint)wParam), lParam);
        switch (signal.Step)
        {
            case SessionEndStep.Asked:
                DeckleShellSource.Log.SessionEndAsked(signal.Reason, signal.Critical);
                return (IntPtr)1;

            case SessionEndStep.Ending:
                DeckleShellSource.Log.SessionEnding(signal.Reason, signal.Critical);
                try { _flushSinks(); }
                catch (Exception ex)
                {
                    DeckleShellSource.Log.SessionEndFlushFailed(ExceptionTypeName.Of(ex), ex.Message);
                }
                return IntPtr.Zero;

            case SessionEndStep.Cancelled:
                DeckleShellSource.Log.SessionEndCancelled(signal.Reason);
                return IntPtr.Zero;

            default:
                return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_hwnd != IntPtr.Zero) NativeMethods.DestroyWindow(_hwnd);
        if (_classAtom != 0) NativeMethods.UnregisterClass(ClassName, _hInstance);
    }
}
