using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell.TaskbarCover;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

public sealed partial class TaskbarCoverHost
{
    public bool IsRunning => _running;

    public bool Start()
    {
        lock (_stateLock)
        {
            if (_running) return true;

            if (_defunctThread is { } defunct)
            {
                if (!defunct.Join(TimeSpan.Zero))
                {
                    DeckleShellTaskbarCoverSource.Log.HostStartFailed("previous_worker_alive", "", "");
                    return false;
                }
                _defunctThread = null;
            }

            using var ready = new ManualResetEventSlim(false);
            Exception? startError = null;
            bool started = false;

            _thread = new Thread(() =>
            {
                try
                {
                    SetupWindow();
                    started = true;
                }
                catch (Exception ex)
                {
                    startError = ex;
                    TearDown();
                }
                finally
                {
                    ready.Set();
                }

                if (started)
                {
                    BootstrapState();
                    RunPump();
                    TearDown();
                }
            })
            {
                Name = "Deckle TaskbarCover",
                IsBackground = true,
            };
            _thread.Start();
            ready.Wait();

            if (!started)
            {
                DeckleShellTaskbarCoverSource.Log.HostStartFailed(
                    "setup_failed",
                    ExceptionTypeName.Of(startError, "(unknown)"), startError?.Message ?? "(no message)");
                _thread = null;
                return false;
            }

            _running = true;
            AppDomain.CurrentDomain.UnhandledException += OnProcessEnding;
            AppDomain.CurrentDomain.ProcessExit += OnProcessEnding;
            _foreground.Changed += OnForegroundChanged;
            PostMessage(_hwnd, WM_APP_APPROACH, IntPtr.Zero, IntPtr.Zero);
            return true;
        }
    }

    public void Stop()
    {
        Thread? thread;
        uint threadId;
        lock (_stateLock)
        {
            if (!_running || _thread is null) return;
            _running = false;
            _foreground.Changed -= OnForegroundChanged;
            thread = _thread;
            threadId = _threadId;
            _thread = null;
        }

        PostThreadMessage(threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        bool joined = thread.Join(TimeSpan.FromSeconds(3));

        if (!joined) OnProcessEnding(null, EventArgs.Empty);
        AppDomain.CurrentDomain.UnhandledException -= OnProcessEnding;
        AppDomain.CurrentDomain.ProcessExit -= OnProcessEnding;

        if (!joined)
        {
            lock (_stateLock) { _defunctThread = thread; }
            DeckleShellTaskbarCoverSource.Log.HostStopTimedOut();
            return;
        }
        DeckleShellTaskbarCoverSource.Log.HostStopped();
    }

    public void Dispose() => Stop();

    private void SetupWindow()
    {
        _threadId = GetCurrentThreadId();

        _hInstance = NativeMethods.GetModuleHandle(null);
        if (_hInstance == IntPtr.Zero)
            throw new InvalidOperationException(
                $"GetModuleHandle failed (Win32 err {Marshal.GetLastWin32Error()})");

        _wmTaskbarCreated = RegisterWindowMessage("TaskbarCreated");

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

        if (!TryCreateAnchorWindow(out _hwnd))
            throw new InvalidOperationException(
                $"CreateWindowEx failed (Win32 err {Marshal.GetLastWin32Error()})");

        _cursorHookDelegate = OnLocationChange;
        _cursorHook = SetWinEventHook(
            EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE,
            IntPtr.Zero, _cursorHookDelegate, 0, 0, WINEVENT_OUTOFCONTEXT);
        if (_cursorHook == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                $"SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE) failed (Win32 err {Marshal.GetLastWin32Error()})");
        }

        _cloakHook = SetWinEventHook(
            EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED,
            IntPtr.Zero, _cursorHookDelegate, 0, 0, WINEVENT_OUTOFCONTEXT);

        _ = Deckle.Vision.WindowEdgeReader.RequestBorderlessAsync();

        if (!WTSRegisterSessionNotification(_hwnd, NOTIFY_FOR_THIS_SESSION))
            DeckleShellTaskbarCoverSource.Log.SessionNotifyFailed(Marshal.GetLastWin32Error());

        DeckleShellTaskbarCoverSource.Log.HostStarted();
        DeckleShellTaskbarCoverSource.Log.HostStartedDetail(_hwnd.ToInt64(), (int)_threadId);
    }

    private bool TryCreateAnchorWindow(out IntPtr hwnd)
    {
        hwnd = NativeMethods.CreateWindowEx(
            dwExStyle:    NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE,
            lpClassName:  ClassName,
            lpWindowName: null,
            dwStyle:      WS_POPUP,
            x: 0, y: 0, nWidth: 0, nHeight: 0,
            hWndParent:   IntPtr.Zero,
            hMenu:        IntPtr.Zero,
            hInstance:    _hInstance,
            lpParam:      IntPtr.Zero);

        return hwnd != IntPtr.Zero;
    }
}
