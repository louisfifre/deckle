using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Localization;

namespace Deckle.Hud;

// WinUI 3 reapplies WS_DLGFRAME and WS_EX_WINDOWEDGE even after they are stripped; zero WM_NCCALCSIZE instead.
// Keep the WM_NCCALCSIZE subclass delegate in an instance field, or the GC collects it.
public sealed partial class HudWindow : Window
{
    private const int HUD_WIDTH         = 272;
    private const int HUD_HEIGHT        =  78;
    internal const int HUD_BOTTOM_MARGIN =  96;

    private const double NEAR_RADIUS_DIP = 10;
    private const double FAR_RADIUS_DIP  = 128;
    private const byte   MAX_ALPHA       = 255;
    private const byte   MIN_ALPHA       = 40;

    private readonly IntPtr _hwnd;

    private readonly CursorMovementSignal _cursorSignal;

    private double _dpiScale = 1.0;

    private byte _currentAlpha = MAX_ALPHA;
    private bool _proximityActive;

    private NativeMethods.SubclassProc? _subclassDelegate;
    private static readonly UIntPtr SubclassId = new(0x48554450);

    private HudState _state = HudState.Hidden;
    private MessageKind _messageKind;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _messageHideTimer;
    private int _zOrderProbeGeneration;

    private readonly ProximityRollupAggregator _proximityRollup = new();
    private bool _proximityRollupEnabled;
    private System.Diagnostics.Stopwatch? _proximitySessionStopwatch;

    private const int FADE_IN_MS = 150;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _fadeTimer;
    private DateTime _fadeStartUtc;
    private byte _fadeTarget;
    private bool _fadeInActivateProximityOnComplete;

    public event EventHandler<bool>? MainHudVisibilityChanged;

    public IntPtr Hwnd             => _hwnd;
    public bool   IsMainHudShown   => _state != HudState.Hidden;

    public HudWindow(CursorMovementSignal cursorSignal)
    {
        _cursorSignal = cursorSignal;

        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);
        AnimationPreference.Instance.Changed += OnAnimationPreferenceChanged;
        ApplyContentTransition(AnimationPreference.Instance.AnimationsEnabled);

        _dpiScale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));

        SystemBackdrop = new ActiveMicaBackdrop();

        Title = Loc.Get("Hud_WindowTitle");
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
            new IntPtr(
                ex
                | NativeMethods.WS_EX_LAYERED
                | NativeMethods.WS_EX_TOOLWINDOW
                | NativeMethods.WS_EX_NOACTIVATE
                | NativeMethods.WS_EX_TRANSPARENT));
        NativeMethods.SetLayeredWindowAttributes(
            _hwnd, 0, MAX_ALPHA, NativeMethods.LWA_ALPHA);

        // Install the subclass before SWP_FRAMECHANGED: Windows sends WM_NCCALCSIZE in response to it.
        _subclassDelegate = SubclassCallback;
        NativeMethods.SetWindowSubclass(_hwnd, _subclassDelegate, SubclassId, IntPtr.Zero);

        NativeMethods.SetWindowPos(
            _hwnd, IntPtr.Zero, 0, 0, 0, 0,
            NativeMethods.SWP_FRAMECHANGED |
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE |
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);

        if (Content is Microsoft.UI.Xaml.FrameworkElement root)
        {
            _lastTheme = root.ActualTheme;
            root.ActualThemeChanged += OnRootActualThemeChanged;
        }
        _themeCheck = new ThemeFollowCheck(this, "hud", ReportTheme);

        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            Hide();
        };
    }

    private Microsoft.UI.Xaml.ElementTheme _lastTheme;
    private readonly ThemeFollowCheck _themeCheck;

    private void ReportTheme() => SurfaceThemeProbe.Emit("hud", this, Chrono.DigitForeground, Message.TitleForeground);

    private void OnRootActualThemeChanged(Microsoft.UI.Xaml.FrameworkElement sender, object args)
    {
        var to = sender.ActualTheme;
        if (to == _lastTheme) return;
        string source = ThemeRequestSourceProbe.Consume() ?? "system";
        DeckleThemeSource.Log.ThemeChanged(
            "hud", _lastTheme.ToString(), to.ToString(), source);
        _lastTheme = to;
    }

    internal static readonly TimeSpan SuccessDuration = TimeSpan.FromSeconds(2);

    public void OnAudioLevel(float rms) => Chrono.UpdateAudioLevel(rms);

    public void OnUtteranceProgress(bool active, float progress, int completed)
        => Chrono.UpdateUtteranceProgress(active, progress, completed);

    private void OnAnimationPreferenceChanged(bool enabled)
    {
        EnqueueUI(() =>
        {
            ApplyContentTransition(enabled);
            if (!enabled)
                CompleteFadeInImmediately();
        });
    }

    private void EnqueueUI(Action a)
    {
        if (DispatcherQueue.HasThreadAccess) a();
        else
        {
            DispatcherQueue.TryEnqueueObserved(
                "ui-update", "hud-window",
                () => a(),
                "HUD", "ui action");
        }
    }

    private IntPtr SubclassCallback(
        IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam,
        UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == NativeMethods.WM_DPICHANGED)
        {
            _dpiScale = Dpi.ScaleOf((uint)(wParam.ToInt32() & 0xFFFF));
        }

        if (uMsg == NativeMethods.WM_NCCALCSIZE)
        {
            return IntPtr.Zero;
        }

        return NativeMethods.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private void SetAlphaImmediate(byte alpha)
    {
        _currentAlpha = alpha;
        NativeMethods.SetLayeredWindowAttributes(_hwnd, 0, alpha, NativeMethods.LWA_ALPHA);
    }
}
