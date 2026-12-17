using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Localization;

namespace Deckle.Shell;

public sealed class TrayIconManager : IDisposable
{
    private const string ClassName = "DeckleTrayIconHost";

    private const uint ReaddRetryDelayMs = 500;
    private static readonly UIntPtr ReaddTimerId = new(1);

    private IntPtr _hInstance;
    private ushort _classAtom;
    private IntPtr _hwnd;
    private uint   _wmTaskbarCreated;

    private readonly (IntPtr Icon, bool Owned)[] _icons = new (IntPtr, bool)[6];
    private bool   _disposed;

    private TrayIconRegistration? _registration;

    // Kept in a field: native code holds only the function pointer, and the GC would collect the delegate.
    private NativeMethods.WndProc? _wndProcDelegate;

    private readonly object _statusGate = new();
    private readonly string _tip;
    private bool   _isRecording;
    private int    _runningRewrites;
    private bool   _hasIncident;

    public TrayIconManager() : this(Loc.Get("Tray_Tooltip")) { }

    internal TrayIconManager(string tip) => _tip = tip;

    internal void UseRegistration(TrayIconRegistration registration)
    {
        lock (_statusGate) _registration = registration;
    }

    public event Action? LeftClickRequested;

    public event Action? DoubleClickRequested;

    public event Action? RightClickRequested;

    // Explorer sends TaskbarCreated to top-level windows when it rebuilds the taskbar, with an empty notification area: the icon is added again.
    public event Action? TaskbarCreated;

    public void Register()
    {
        foreach (MarkState state in Enum.GetValues<MarkState>())
        foreach (bool incident in new[] { false, true })
            _icons[IconIndex(state, incident)] = LoadIconFromFile(state, incident);

        CreateOwnerWindow();

        lock (_statusGate)
        {
            _registration = new TrayIconRegistration(_hwnd, new Win32NotifyIconApi());
            _registration.Update(_tip, CurrentIcon());
        }
        if (_registration.Add() == TrayIconReaddOutcome.Added) return;

        DeckleShellSource.Log.TrayIconAddRefused(Marshal.GetLastWin32Error());
        NativeMethods.SetTimer(_hwnd, ReaddTimerId, ReaddRetryDelayMs, IntPtr.Zero);
    }

    private static int IconIndex(MarkState state, bool incident)
        => (int)state + (incident ? 3 : 0);

    internal static MarkState MarkFor(bool recording, bool rewriting)
        => recording ? MarkState.Recording
         : rewriting ? MarkState.Rewriting
         : MarkState.Rest;

    private IntPtr CurrentIcon()
        => _icons[IconIndex(MarkFor(_isRecording, _runningRewrites > 0), _hasIncident)].Icon;

    private void CreateOwnerWindow()
    {
        _hInstance = NativeMethods.GetModuleHandle(null);
        if (_hInstance == IntPtr.Zero)
            throw new InvalidOperationException(
                $"GetModuleHandle failed (Win32 err {Marshal.GetLastWin32Error()})");

        _wmTaskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");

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
            _classAtom = 0;
            throw new InvalidOperationException(
                $"CreateWindowEx('{ClassName}') failed (Win32 err {error})");
        }

        DeckleShellSource.Log.TrayIconHostCreated(_hwnd.ToInt64(), _wmTaskbarCreated);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == NativeMethods.WM_TRAY)
        {
            uint mouseEvent = (uint)(lParam.ToInt64() & 0xFFFF);

            if (mouseEvent == NativeMethods.WM_RBUTTONUP)
            {
                RightClickRequested?.Invoke();
                return IntPtr.Zero;
            }

            if (mouseEvent == NativeMethods.WM_LBUTTONUP)
            {
                LeftClickRequested?.Invoke();
                return IntPtr.Zero;
            }

            if (mouseEvent == NativeMethods.WM_LBUTTONDBLCLK)
            {
                DoubleClickRequested?.Invoke();
                return IntPtr.Zero;
            }

            return IntPtr.Zero;
        }

        if (_wmTaskbarCreated != 0 && msg == _wmTaskbarCreated)
        {
            DeckleShellSource.Log.TaskbarRecreated();
            TryReadd();
            TaskbarCreated?.Invoke();
            return IntPtr.Zero;
        }

        if (msg == NativeMethods.WM_TIMER && unchecked((nuint)(nint)wParam) == ReaddTimerId)
        {
            TryReadd();
            return IntPtr.Zero;
        }

        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void TryReadd()
    {
        if (_registration is null || _disposed) return;

        TrayIconReaddOutcome outcome = _registration.Readd();
        int error = outcome == TrayIconReaddOutcome.Added ? 0 : Marshal.GetLastWin32Error();
        DeckleShellSource.Log.TrayIconReaddAttempt(
            _registration.ReaddAttempts, TrayIconRegistration.MaxReaddAttempts, outcome.ToString(), error);

        switch (outcome)
        {
            case TrayIconReaddOutcome.Added:
                NativeMethods.KillTimer(_hwnd, ReaddTimerId);
                DeckleShellSource.Log.TrayIconRestored();
                break;

            case TrayIconReaddOutcome.RetryLater:
                NativeMethods.SetTimer(_hwnd, ReaddTimerId, ReaddRetryDelayMs, IntPtr.Zero);
                break;

            case TrayIconReaddOutcome.GaveUp:
                NativeMethods.KillTimer(_hwnd, ReaddTimerId);
                DeckleShellSource.Log.TrayIconRestoreFailed(_registration.ReaddAttempts, error);
                break;
        }
    }

    public NativeMethods.RECT? GetIconRect()
    {
        if (_registration is not { IsAdded: true }) return null;

        var id = new NOTIFYICONIDENTIFIER
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONIDENTIFIER>(),
            hWnd = _hwnd,
            uID = TrayIconRegistration.IconId,
            guidItem = Guid.Empty,
        };

        int hr = NativeMethods.Shell_NotifyIconGetRect(ref id, out NativeMethods.RECT rect);
        return hr >= 0 ? rect : null;
    }

    public void UpdateStatus(bool isRecording)
    {
        lock (_statusGate)
        {
            _isRecording = isRecording;
            _registration?.Update(_tip, CurrentIcon());
        }
    }

    public void RewriteBegan() => CountRewrites(+1);

    public void RewriteEnded() => CountRewrites(-1);

    private void CountRewrites(int delta)
    {
        lock (_statusGate)
        {
            bool shown = _runningRewrites > 0;
            _runningRewrites = Math.Max(0, _runningRewrites + delta);
            if (shown == _runningRewrites > 0) return;
            _registration?.Update(_tip, CurrentIcon());
        }
    }

    internal MarkState Mark
    {
        get { lock (_statusGate) return MarkFor(_isRecording, _runningRewrites > 0); }
    }

    public void SetIncidentIndicator(bool shown)
    {
        lock (_statusGate)
        {
            if (_hasIncident == shown) return;
            _hasIncident = shown;
            _registration?.Update(_tip, CurrentIcon());
        }
    }

    internal static (IntPtr hIcon, bool owned) LoadIconFromFile(MarkState mark, bool incident)
    {
        string? path = IconAssets.ResolveTrayIconPath(mark, incident);
        string reason = "asset_missing";
        int error = 0;
        if (path is not null)
        {
            IntPtr hIcon = NativeMethods.LoadImage(
                IntPtr.Zero, path,
                NativeMethods.IMAGE_ICON, 32, 32,
                NativeMethods.LR_LOADFROMFILE);

            if (hIcon != IntPtr.Zero)
                return (hIcon, owned: true);

            reason = "load_failed";
            error = Marshal.GetLastWin32Error();
        }

        string state = mark switch
        {
            MarkState.Recording => "recording",
            MarkState.Rewriting => "rewriting",
            _                   => "idle",
        } + (incident ? "_incident" : "");
        DeckleShellSource.Log.TrayIconFallback(state, reason, error);
        const nint IDI_APPLICATION = 32512;
        return (NativeMethods.LoadIcon(IntPtr.Zero, new IntPtr(IDI_APPLICATION)), owned: false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_hwnd != IntPtr.Zero)
            NativeMethods.KillTimer(_hwnd, ReaddTimerId);

        _registration?.Delete();

        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_hwnd);
            DeckleShellSource.Log.TrayIconHostDestroyed(_hwnd.ToInt64());
            _hwnd = IntPtr.Zero;
        }

        if (_classAtom != 0)
        {
            NativeMethods.UnregisterClass(ClassName, _hInstance);
            _classAtom = 0;
        }

        foreach ((IntPtr icon, bool owned) in _icons)
        {
            if (owned && icon != IntPtr.Zero) NativeMethods.DestroyIcon(icon);
        }
    }
}
