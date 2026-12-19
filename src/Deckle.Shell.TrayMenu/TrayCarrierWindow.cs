using System;
using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace Deckle.Shell.TrayMenu;

public sealed class TrayCarrierWindow : IDisposable
{
    private const int GWLP_HWNDPARENT = -8;

    private readonly IntPtr _ownerHwnd;
    private readonly string _windowName;
    private bool _loaded;
    private bool _disposed;

    private readonly NativeMethods.SubclassProc _subclassProc;
    private static readonly UIntPtr SubclassId = new(0x5452_4143);

    private IntPtr _activationTarget;

    private NativeMethods.RECT? _pinned;

    public Window Window { get; }

    public Frame Frame { get; }

    public IntPtr Hwnd { get; }

    public AppWindow AppWindow { get; }

    public bool IsVisible { get; private set; }

    public event Action? Deactivated;

    public TrayCarrierWindow(IntPtr ownerHwnd, string windowName)
    {
        _ownerHwnd = ownerHwnd;
        _windowName = windowName;

        Window = new Window();
        Frame = new Frame
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        Window.Content = Frame;

        Hwnd = WindowNative.GetWindowHandle(Window);
        AppWindow = Window.AppWindow;

        NativeMethods.SetWindowLongPtr(Hwnd, GWLP_HWNDPARENT, _ownerHwnd);

        IntPtr exStyle = NativeMethods.GetWindowLongPtr(Hwnd, NativeMethods.GWL_EXSTYLE);
        IntPtr newExStyle = new(exStyle.ToInt64() | (long)NativeMethods.WS_EX_LAYERED);
        NativeMethods.SetWindowLongPtr(Hwnd, NativeMethods.GWL_EXSTYLE, newExStyle);
        NativeMethods.SetLayeredWindowAttributes(Hwnd, 0, 0, NativeMethods.LWA_ALPHA);

        KeepOutOfSwitchers();
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsResizable = false;
            presenter.IsAlwaysOnTop = true;
            presenter.SetBorderAndTitleBar(false, false);
        }

        Window.Activated += OnWindowActivated;
        Frame.Loaded += OnFrameLoaded;

        _subclassProc = OnSubclassMessage;
        NativeMethods.SetWindowSubclass(Hwnd, _subclassProc, SubclassId, IntPtr.Zero);
    }

    private void KeepOutOfSwitchers()
    {
        try
        {
            AppWindow.IsShownInSwitchers = false;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or NotImplementedException)
        {
            IntPtr exStyle = NativeMethods.GetWindowLongPtr(Hwnd, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLongPtr(Hwnd, NativeMethods.GWL_EXSTYLE,
                new IntPtr(exStyle.ToInt64() | NativeMethods.WS_EX_TOOLWINDOW));
            DeckleShellTrayMenuSource.Log.SwitcherExclusionRefused(_windowName, ex.HResult);
        }
    }

    private IntPtr OnSubclassMessage(
        IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam,
        UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == NativeMethods.WM_ACTIVATE
            && (wParam.ToInt64() & 0xFFFF) == NativeMethods.WA_INACTIVE)
        {
            _activationTarget = lParam;
        }
        // Windows moved the activated anchor onto the work area's edge when the icon straddles the taskbar band (x=-16 to 64 at 200 %, 2026-12-15), and the menu opened 80 px from the icon: the anchor stays on the icon while shown.
        else if (uMsg == TrayMenuNativeMethods.WM_WINDOWPOSCHANGING && _pinned is { } pin)
        {
            var pos = Marshal.PtrToStructure<TrayMenuNativeMethods.WINDOWPOS>(lParam);
            var held = TrayAnchorPin.Hold(
                (pos.x, pos.y, pos.cx, pos.cy, pos.flags), (pin.left, pin.top, pin.right, pin.bottom));
            if (held.Changed)
            {
                DeckleShellTrayMenuSource.Log.AnchorMoveRefused(_windowName, pos.x, pos.y, pin.left, pin.top);
                pos.x = held.X;
                pos.y = held.Y;
                pos.cx = held.Cx;
                pos.cy = held.Cy;
                Marshal.StructureToPtr(pos, lParam, false);
            }
        }
        return NativeMethods.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    public void ShowAt(NativeMethods.RECT anchor)
    {
        if (_disposed) return;

        int width = Math.Max(1, anchor.right - anchor.left);
        int height = Math.Max(1, anchor.bottom - anchor.top);
        _pinned = new NativeMethods.RECT { left = anchor.left, top = anchor.top, right = anchor.left + width, bottom = anchor.top + height };
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32
        {
            X = anchor.left,
            Y = anchor.top,
            Width = width,
            Height = height,
        });

        IsVisible = true;
        NativeMethods.ShowWindow(Hwnd, TrayMenuNativeMethods.SW_SHOWNORMAL);
        NativeMethods.SetForegroundWindow(Hwnd);

        WindowingProbe.EmitWindowPositioned(Hwnd, _windowName, "CursorRelative");
        WindowingProbe.EmitPopupAnchored(
            Hwnd, _windowName, anchor.left, anchor.top, width, height);
    }

    public void Hide()
    {
        IsVisible = false;
        _pinned = null;
        if (Hwnd != IntPtr.Zero)
            NativeMethods.ShowWindow(Hwnd, NativeMethods.SW_HIDE);
    }

    private void OnFrameLoaded(object sender, RoutedEventArgs e)
    {
        DeckleShellTrayMenuSource.Log.FrameLoaded(_loaded);

        if (_loaded) return;
        _loaded = true;

        FinalizePopupWindow();
    }

    private void FinalizePopupWindow()
    {
        IntPtr styleBefore = NativeMethods.GetWindowLongPtr(Hwnd, NativeMethods.GWL_STYLE);
        IntPtr newStyle = new((long)TrayMenuNativeMethods.WS_POPUPWINDOW);
        NativeMethods.SetWindowLongPtr(Hwnd, NativeMethods.GWL_STYLE, newStyle);
        NativeMethods.SetWindowPos(
            Hwnd, IntPtr.Zero, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE
                | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_FRAMECHANGED);
        DeckleShellTrayMenuSource.Log.CarrierStyleFinalized(
            styleBefore.ToInt64(), newStyle.ToInt64());
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        DeckleShellTrayMenuSource.Log.WindowActivated(
            args.WindowActivationState.ToString(), IsVisible);

        if (args.WindowActivationState != WindowActivationState.Deactivated || !IsVisible)
            return;

        IntPtr target = _activationTarget;
        _activationTarget = IntPtr.Zero;
        if (TrayWindowOwnership.IsOwnedBy(target, Hwnd, GetOwner))
        {
            DeckleShellTrayMenuSource.Log.ActivationMovedToOwnedPopup(target.ToInt64());
            return;
        }

        Deactivated?.Invoke();
    }

    private static IntPtr GetOwner(IntPtr hwnd)
        => NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Window.Activated -= OnWindowActivated;
        Frame.Loaded -= OnFrameLoaded;
        NativeMethods.RemoveWindowSubclass(Hwnd, _subclassProc, SubclassId);
        Window.Close();
    }
}
