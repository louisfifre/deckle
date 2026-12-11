using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Localization;

namespace Deckle.Hud;

// RIDEV_INPUTSINK is per process and usage, so a per-window Raw Input sink is impossible; share one sink.
public sealed partial class HudOverlayWindow : Window
{
    public const int HUD_WIDTH  = 272;
    public const int HUD_HEIGHT = 78;

    private const double NEAR_RADIUS_DIP = 10;
    private const double FAR_RADIUS_DIP  = 256;
    private const byte   MAX_ALPHA       = 255;
    private const byte   MIN_ALPHA       = 40;

    private readonly IntPtr _hwnd;
    private LayeredAlphaAnimator? _fade;

    private double _dpiScale = 1.0;

    private NativeMethods.SubclassProc? _subclassDelegate;
    private static readonly UIntPtr SubclassId = new(0x48554F56);

    private readonly CursorMovementSignal _cursorSignal;
    private bool _proximityActive;
    private byte _proximityAlpha = MAX_ALPHA;

    private bool _fadeInPending;
    private DateTime _fadeInStartUtc;

    public HudOverlayWindow(CursorMovementSignal cursorSignal)
    {
        _cursorSignal = cursorSignal;

        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        _dpiScale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));

        SystemBackdrop = new ActiveMicaBackdrop();
        Title = Loc.Get("HudOverlay_WindowTitle");
        IconAssets.ApplyToWindow(AppWindow);

        var presenter = OverlappedPresenter.Create();
        presenter.IsMinimizable = false;
        presenter.IsMaximizable = false;
        presenter.IsResizable   = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        AppWindow.SetPresenter(presenter);

        uint cornerPref = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref cornerPref, sizeof(uint));
        uint borderColor = NativeMethods.DWMWA_COLOR_DEFAULT;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd, NativeMethods.DWMWA_BORDER_COLOR,
            ref borderColor, sizeof(uint));
        uint ncPolicy = NativeMethods.DWMNCRP_DISABLED;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd, NativeMethods.DWMWA_NCRENDERING_POLICY,
            ref ncPolicy, sizeof(uint));

        var ex = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        NativeMethods.SetWindowLongPtr(
            _hwnd, NativeMethods.GWL_EXSTYLE,
            new IntPtr(ex | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TRANSPARENT));
        NativeMethods.SetLayeredWindowAttributes(_hwnd, 0, 0, NativeMethods.LWA_ALPHA);

        _subclassDelegate = SubclassCallback;
        NativeMethods.SetWindowSubclass(_hwnd, _subclassDelegate, SubclassId, IntPtr.Zero);

        NativeMethods.SetWindowPos(
            _hwnd, IntPtr.Zero, 0, 0, 0, 0,
            NativeMethods.SWP_FRAMECHANGED |
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE |
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);

        _fade = new LayeredAlphaAnimator(_hwnd, DispatcherQueue, initialAlpha: 0);
        AnimationPreference.Instance.Changed += OnAnimationPreferenceChanged;

        if (Content is Microsoft.UI.Xaml.FrameworkElement root)
        {
            _lastTheme = root.ActualTheme;
            root.ActualThemeChanged += OnRootActualThemeChanged;
        }
    }

    private Microsoft.UI.Xaml.ElementTheme _lastTheme;

    private void OnRootActualThemeChanged(Microsoft.UI.Xaml.FrameworkElement sender, object args)
    {
        var to = sender.ActualTheme;
        if (to == _lastTheme) return;
        string source = ThemeRequestSourceProbe.Consume() ?? "system";
        DeckleThemeSource.Log.ThemeChanged(
            "hud-overlay", _lastTheme.ToString(), to.ToString(), source);
        _lastTheme = to;
    }

    public IntPtr Hwnd => _hwnd;

    private void OnAnimationPreferenceChanged(bool enabled)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            _fade?.SetAnimationsEnabled(enabled);
            return;
        }

        DispatcherQueue.TryEnqueueObserved(
            "ui-update", "hud-overlay-window",
            () => _fade?.SetAnimationsEnabled(enabled),
            "HUD", "animation preference change");
    }

    public void ApplyPayload(int severity, string title, string body)
    {
        MessageKind kind = severity switch
        {
            0 => MessageKind.Informational,
            1 => MessageKind.Warning,
            _ => MessageKind.Critical,
        };
        Message.Show(new MessagePayload(kind, title, body, TimeSpan.Zero));
    }

    public (int Width, int Height) GetSizePx()
    {
        uint dpi = NativeMethods.GetDpiForWindow(_hwnd);
        double scale = Dpi.ScaleOf(dpi);
        return (
            Dpi.ToPixels(HUD_WIDTH, scale),
            Dpi.ToPixels(HUD_HEIGHT, scale));
    }

    public void ShowAt(int xPx, int yPx)
    {
        var (w, h) = GetSizePx();
        try
        {
            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(xPx, yPx, w, h));
            WindowingProbe.ReportPlacement("hud-overlay", "move_and_resize", ok: true);
        }
        catch (Exception ex)
        {
            WindowingProbe.ReportPlacementFailure("hud-overlay", "move_and_resize", ex);
        }

        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNOACTIVATE);
        bool setposOk = NativeMethods.SetWindowPos(
            _hwnd, NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOACTIVATE);
        WindowingProbe.ReportShow(
            "hud-overlay", "setwindowpos_topmost",
            setposOk, setposOk ? 0 : Marshal.GetLastWin32Error());

        WindowingProbe.EmitWindowPositioned(_hwnd, "hud-overlay", "absolute");
    }

    public void FadeIn(Action? onComplete = null)
    {
        byte fromAlpha = _fade?.CurrentAlpha ?? 0;
        EndFadeIn("cancelled");
        DeckleHudSource.Log.FadeInStarted("overlay", 150, fromAlpha, MAX_ALPHA);
        _fadeInPending = true;
        _fadeInStartUtc = DateTime.UtcNow;

        _fade?.FadeTo(MAX_ALPHA, onComplete: () =>
        {
            EndFadeIn("completed");
            _proximityAlpha = MAX_ALPHA;
            BeginProximityMode();
            onComplete?.Invoke();
        });
    }

    public void FadeOut(Action? onComplete = null)
    {
        EndFadeIn("cancelled");
        EndProximityMode();
        _fade?.FadeTo(0, onComplete: onComplete);
    }

    private void EndFadeIn(string outcome)
    {
        if (!_fadeInPending) return;
        _fadeInPending = false;
        int elapsedMs = (int)(DateTime.UtcNow - _fadeInStartUtc).TotalMilliseconds;
        DeckleHudSource.Log.FadeInEnded("overlay", outcome, elapsedMs, _fade?.CurrentAlpha ?? 0);
    }

    private void BeginProximityMode()
    {
        if (_proximityActive) return;
        if (!Settings.SettingsService.Instance.Current.Overlay.FadeOnProximity) return;

        _proximityActive = true;
        _cursorSignal.Moved += UpdateProximity;

        UpdateProximity();
    }

    private void EndProximityMode()
    {
        if (!_proximityActive) return;
        _cursorSignal.Moved -= UpdateProximity;
        _proximityActive = false;
    }

    private void UpdateProximity()
    {
        if (!NativeMethods.GetCursorPos(out var cursor)) return;

        var pos  = AppWindow.Position;
        var size = AppWindow.Size;
        int left   = pos.X;
        int top    = pos.Y;
        int right  = pos.X + size.Width;
        int bottom = pos.Y + size.Height;

        double distancePx = ProximityFade.DistanceToRectPx(cursor.X, cursor.Y, left, top, right, bottom);
        byte alpha = ProximityFade.Alpha(distancePx, _dpiScale, NEAR_RADIUS_DIP, FAR_RADIUS_DIP, MIN_ALPHA, MAX_ALPHA);
        if (alpha == _proximityAlpha) return;
        _proximityAlpha = alpha;
        _fade?.FadeTo(alpha, instant: true);
    }

    public void ForceClose()
    {
        AnimationPreference.Instance.Changed -= OnAnimationPreferenceChanged;
        EndProximityMode();
        EndFadeIn("cancelled");
        _fade?.Cancel();

        if (_subclassDelegate is not null)
        {
            NativeMethods.RemoveWindowSubclass(_hwnd, _subclassDelegate, SubclassId);
            _subclassDelegate = null;
        }
        Close();
    }

    private IntPtr SubclassCallback(
        IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam,
        UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == NativeMethods.WM_DPICHANGED)
        {
            _dpiScale = Dpi.ScaleOf((uint)(wParam.ToInt32() & 0xFFFF));
        }

        // WinUI 3 reapplies WS_DLGFRAME / WS_EX_WINDOWEDGE; a zero non-client area leaves them nothing to paint into.
        if (uMsg == NativeMethods.WM_NCCALCSIZE)
        {
            return IntPtr.Zero;
        }
        return NativeMethods.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }
}
