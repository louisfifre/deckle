using System.Runtime.InteropServices;
using Deckle.Core;

namespace Deckle.Shell;

// A message-only window never receives the TaskbarCreated broadcast; WM_HOTKEY goes to the thread that registered.
public sealed class MessageOnlyHost : IDisposable
{
    private const string ClassName = "WhispMessageHost";

    private readonly IntPtr _hInstance;
    private readonly ushort _classAtom;
    private readonly IntPtr _hwnd;

    private static readonly NativeMethods.WndProc WndProcDelegate = WndProc;

    private bool _disposed;

    public IntPtr Hwnd => _hwnd;

    public MessageOnlyHost()
    {
        _hInstance = NativeMethods.GetModuleHandle(null);
        if (_hInstance == IntPtr.Zero)
            throw new InvalidOperationException(
                $"GetModuleHandle failed (Win32 err {Marshal.GetLastWin32Error()})");

        var wc = new WNDCLASSEX
        {
            cbSize        = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc   = Marshal.GetFunctionPointerForDelegate(WndProcDelegate),
            hInstance     = _hInstance,
            lpszClassName = ClassName,
        };

        _classAtom = NativeMethods.RegisterClassEx(ref wc);
        if (_classAtom == 0)
            throw new InvalidOperationException(
                $"RegisterClassEx('{ClassName}') failed (Win32 err {Marshal.GetLastWin32Error()})");

        _hwnd = NativeMethods.CreateWindowEx(
            dwExStyle:   0,
            lpClassName: ClassName,
            lpWindowName: null,
            dwStyle:     0,
            x: 0, y: 0, nWidth: 0, nHeight: 0,
            hWndParent:  NativeMethods.HWND_MESSAGE,
            hMenu:       IntPtr.Zero,
            hInstance:   _hInstance,
            lpParam:     IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            NativeMethods.UnregisterClass(ClassName, _hInstance);
            throw new InvalidOperationException(
                $"CreateWindowEx(HWND_MESSAGE) failed (Win32 err {err})");
        }

        DeckleShellSource.Log.MessageOnlyHostCreated(_hwnd.ToInt64());
    }

    private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        => NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_hwnd);
            DeckleShellSource.Log.MessageOnlyHostDestroyed(_hwnd.ToInt64());
        }

        if (_classAtom != 0)
            NativeMethods.UnregisterClass(ClassName, _hInstance);
    }
}
