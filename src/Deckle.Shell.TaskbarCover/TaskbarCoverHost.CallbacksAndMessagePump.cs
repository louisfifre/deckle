using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell.TaskbarCover;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

public sealed partial class TaskbarCoverHost
{
    private void BootstrapState()
    {
        RebuildLayout("boot");
    }

    private void RunPump()
    {
        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }

    private void TearDown()
    {
        if (_cursorHook != IntPtr.Zero)
        {
            UnhookWinEvent(_cursorHook);
            _cursorHook = IntPtr.Zero;
        }
        if (_cloakHook != IntPtr.Zero)
        {
            UnhookWinEvent(_cloakHook);
            _cloakHook = IntPtr.Zero;
        }
        RestoreAll("host_stopped");
        StopUnderlayMotion();
        foreach (var band in _bands) DisposeUnderlay(band);
        _bands.Clear();
        _fadedTaskbars = [];
        if (_hwnd != IntPtr.Zero)
        {
            WTSUnRegisterSessionNotification(_hwnd);
            NativeMethods.DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
        if (_classAtom != 0)
        {
            NativeMethods.UnregisterClass(ClassName, _hInstance);
            _classAtom = 0;
        }

        _systemSuspended     = false;
        _layoutKnown         = false;
        _layoutFailureLogged = false;
        _fadeFailureLogged   = false;
        _underlayFailureLogged = false;
        _underlaySoonPending = false;
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (hWnd != _hwnd)
        {
            if (msg == WM_ERASEBKGND && TryPaintUnderlay(hWnd, wParam)) return 1;
            if (msg == WM_SHOWWINDOW && lParam != IntPtr.Zero) return IntPtr.Zero;
            return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
        }

        if (_wmTaskbarCreated != 0 && msg == _wmTaskbarCreated)
        {
            RebuildLayout("taskbar_created");
            return IntPtr.Zero;
        }

        switch (msg)
        {
            case WM_APP_FOREGROUND:
                ApplyForeground(_foreground.Current);
                return IntPtr.Zero;

            case WM_APP_APPROACH:
                if (_requestedApproachDip != _approachDip) RebuildLayout("approach_change");
                return IntPtr.Zero;

            case WM_APP_UNDERLAY_FRAME:
                OnUnderlayFrame();
                return IntPtr.Zero;

            case WM_APP_UNDERLAY_EDGE:
                OnUnderlayEdge(wParam, lParam);
                return IntPtr.Zero;

            case WM_TIMER:
                OnUnderlayTimer((UIntPtr)(ulong)wParam);
                return IntPtr.Zero;

            case WM_SETTINGCHANGE:
                if (lParam != IntPtr.Zero && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet") OnThemeChanged();
                RebuildLayout("setting_change");
                return IntPtr.Zero;

            case WM_DISPLAYCHANGE:
                RebuildLayout("display_change");
                return IntPtr.Zero;

            case WM_POWERBROADCAST:
                if ((uint)wParam == PBT_APMSUSPEND)               EnterSuspendedState("sleep");
                else if ((uint)wParam == PBT_APMRESUMEAUTOMATIC)  ExitSuspendedState("wake");
                break;

            case WM_WTSSESSION_CHANGE:
                if ((uint)wParam == WTS_SESSION_LOCK)        EnterSuspendedState("lock");
                else if ((uint)wParam == WTS_SESSION_UNLOCK) ExitSuspendedState("unlock");
                return IntPtr.Zero;
        }

        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }
}
