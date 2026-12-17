using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Localization;

namespace Deckle.Hud;

public sealed partial class TranscriptPanelWindow : Window
{
    private const int PANEL_WIDTH_DIP = 360;

    private const int EDGE_MARGIN_DIP = HudWindow.HUD_BOTTOM_MARGIN;

    private const int HORIZONTAL_PADDING_DIP = 2 * 16;
    private const int VERTICAL_PADDING_DIP = 2 * 12;

    private const int TEXT_BUDGET_CHARS = 8000;

    private const int REVISION_DIP_MS = 80;
    private const int REVISION_RETURN_MS = 150;

    private static readonly UIntPtr SubclassId = new(0x5452504E);

    private readonly IntPtr _hwnd;
    private readonly CursorMovementSignal _cursorSignal;
    private readonly LayeredAlphaAnimator _fade;

    private double _dpiScale = 1.0;

    private NativeMethods.SubclassProc? _subclassDelegate;

    private string _text = "";
    private bool _takeOpen;
    private bool _shown;
    private bool _rightSide = true;
    private double _lineHeightDip;

    private bool _hiddenWithText;

    private Storyboard? _revisionDip;

    public TranscriptPanelWindow(CursorMovementSignal cursorSignal)
    {
        _cursorSignal = cursorSignal;
        _onCursorMoved = UpdateProximity;

        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);
        _dpiScale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));

        SystemBackdrop = new ActiveMicaBackdrop();
        Title = Loc.Get("TranscriptPanel_WindowTitle");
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

        var ex = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        NativeMethods.SetWindowLongPtr(
            _hwnd, NativeMethods.GWL_EXSTYLE,
            new IntPtr(
                ex
                | NativeMethods.WS_EX_LAYERED
                | NativeMethods.WS_EX_TOOLWINDOW
                | NativeMethods.WS_EX_NOACTIVATE
                | NativeMethods.WS_EX_TRANSPARENT));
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

        TranscriptScroller.SizeChanged += (_, _) => ScrollToEnd();
        TranscriptText.SizeChanged += (_, _) => ScrollToEnd();

        WireThemeTracking();

        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            Hide();
        };
    }

    public void BeginTake() => EnqueueUI(() =>
    {
        if (!Settings.SettingsService.Instance.Current.Overlay.Enabled)
        {
            DeckleHudSource.Log.HudDisplaySuppressed(
                "transcript-panel", "BeginTake", -1, "overlay_disabled");
            return;
        }

        HideCore();
        _text = "";
        _hiddenWithText = false;
        _takeOpen = true;
    });

    public void SetText(string text, bool revised) => EnqueueUI(() =>
    {
        if (!_takeOpen) return;
        string next = TranscriptPanelLayout.TrimToBudget(text, TEXT_BUDGET_CHARS);
        if (next == _text) return;
        _text = next;

        if (!_shown)
        {
            if (_text.Length > 0) ShowFirst();
            return;
        }

        if (revised && AnimationPreference.Instance.AnimationsEnabled)
            CrossFade();
        else
            Render();
    });

    public void EndTake() => EnqueueUI(() => _takeOpen = false);

    public void Hide() => EnqueueUI(() =>
    {
        _hiddenWithText = _takeOpen && _shown;
        _takeOpen = false;
        HideCore();
    });

    public void ShowAgain() => EnqueueUI(() =>
    {
        if (!_hiddenWithText || _shown) return;
        _hiddenWithText = false;
        if (_text.Length > 0) ShowFirst();
    });

    public void KeepOnTop() => TopmostReassert.Apply(_hwnd, "transcript-panel");

    private void ShowFirst()
    {
        _rightSide = Settings.SettingsService.Instance.Current.Overlay.TranscriptPanelSide != "Left";
        _dpiScale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));

        Render();

        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNOACTIVATE);
        bool setposOk = NativeMethods.SetWindowPos(
            _hwnd, NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOSIZE
            | NativeMethods.SWP_NOMOVE
            | NativeMethods.SWP_NOACTIVATE
            | NativeMethods.SWP_SHOWWINDOW);
        WindowingProbe.ReportShow(
            "transcript-panel", "setwindowpos_topmost",
            setposOk, setposOk ? 0 : Marshal.GetLastWin32Error());
        _shown = true;
        ReportTheme();
        SurfacePlacementProbe.Emit("transcript-panel", _hwnd, HudWindow.WorkArea());
        _themeCheck?.Schedule();

        byte target = ComputeProximityAlpha();
        _proximityAlpha = target;
        _fade.FadeTo(target, onComplete: BeginProximity);

        DeckleHudSource.Log.TranscriptPanelVisibilityChanged(true, SideName, _text.Length);
    }

    private void HideCore()
    {
        if (!_shown) return;
        _shown = false;
        EndProximity();
        _fade.FadeTo(0, onComplete: () => NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_HIDE));

        DeckleHudSource.Log.TranscriptPanelVisibilityChanged(false, SideName, _text.Length);
    }

    private string SideName => _rightSide ? "Right" : "Left";

    private void CrossFade()
    {
        if (_revisionDip is not null) return;

        var dip = new Storyboard();
        var toZero = new DoubleAnimation
        {
            To = 0,
            Duration = new Duration(TimeSpan.FromMilliseconds(REVISION_DIP_MS)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
        };
        Storyboard.SetTarget(toZero, TranscriptContent);
        Storyboard.SetTargetProperty(toZero, "Opacity");
        dip.Children.Add(toZero);
        dip.Completed += (_, _) =>
        {
            _revisionDip = null;
            Render();

            var back = new Storyboard();
            var toOne = new DoubleAnimation
            {
                To = 1,
                Duration = new Duration(TimeSpan.FromMilliseconds(REVISION_RETURN_MS)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            Storyboard.SetTarget(toOne, TranscriptContent);
            Storyboard.SetTargetProperty(toOne, "Opacity");
            back.Children.Add(toOne);
            back.Begin();
        };
        _revisionDip = dip;
        dip.Begin();
    }

    private void Render()
    {
        EnsureLineHeight();
        ApplyBlocks();

        const int TEXT_WIDTH_DIP = PANEL_WIDTH_DIP - HORIZONTAL_PADDING_DIP;
        TranscriptText.Width = TEXT_WIDTH_DIP;
        TranscriptFadeText.Width = TEXT_WIDTH_DIP;
        TranscriptText.Measure(new Size(TEXT_WIDTH_DIP, double.PositiveInfinity));
        int contentLines = (int)Math.Round(TranscriptText.DesiredSize.Height / _lineHeightDip);

        var workArea = HudWindow.WorkArea();
        int workAreaHeightDip = (int)Math.Floor(workArea.Height / _dpiScale);
        int maxLines = TranscriptPanelLayout.MaxVisibleLines(
            workAreaHeightDip, EDGE_MARGIN_DIP, VERTICAL_PADDING_DIP, _lineHeightDip);
        int visibleLines = TranscriptPanelLayout.VisibleLines(contentLines, maxLines);

        try
        {
            AppWindow.MoveAndResize(TranscriptPanelLayout.ComputeRectPx(
                workArea, _dpiScale, _rightSide,
                PANEL_WIDTH_DIP, EDGE_MARGIN_DIP, VERTICAL_PADDING_DIP, _lineHeightDip, visibleLines));
            WindowingProbe.ReportPlacement("transcript-panel", "move_and_resize", ok: true);
        }
        catch (Exception ex)
        {
            WindowingProbe.ReportPlacementFailure("transcript-panel", "move_and_resize", ex);
        }
    }

    private const string SeparatorGlyphs = "·  ·  ·";

    private void ApplyBlocks()
    {
        var blocks = TranscriptSubjectBreaks.Split(_text);
        FillBlocks(TranscriptText, blocks, SeparatorBrushSource.Foreground, _lineHeightDip);
        FillBlocks(TranscriptFadeText, blocks, null, _lineHeightDip);
    }

    private static void FillBlocks(
        RichTextBlock target, IReadOnlyList<TranscriptBlock> blocks, Brush? separatorBrush, double lineHeightDip)
    {
        target.Blocks.Clear();
        foreach (TranscriptBlock block in blocks)
        {
            var paragraph = new Paragraph { Margin = new Thickness(0) };
            if (block.IsBreak)
            {
                paragraph.Margin = new Thickness(0, lineHeightDip / 2, 0, lineHeightDip / 2);
                paragraph.TextAlignment = TextAlignment.Center;
                var dots = new Run { Text = SeparatorGlyphs };
                if (separatorBrush is not null) dots.Foreground = separatorBrush;
                paragraph.Inlines.Add(dots);
            }
            else
            {
                paragraph.TextAlignment = TextAlignment.Left;
                for (int i = 0; i < block.Lines.Count; i++)
                {
                    if (i > 0) paragraph.Inlines.Add(new LineBreak());
                    paragraph.Inlines.Add(new Run { Text = block.Lines[i] });
                }
            }
            target.Blocks.Add(paragraph);
        }
    }

    private void EnsureLineHeight()
    {
        if (_lineHeightDip > 0) return;

        var probe = new TextBlock
        {
            Style = (Style)Application.Current.Resources["BodyTextBlockStyle"],
            Text = "Ag",
        };
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double measured = probe.DesiredSize.Height;
        _lineHeightDip = measured > 0 ? measured : TranscriptText.FontSize;

        TranscriptText.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        TranscriptText.LineHeight = _lineHeightDip;
        TranscriptFadeText.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        TranscriptFadeText.LineHeight = _lineHeightDip;
    }

    private void ScrollToEnd()
    {
        double scrollable = TranscriptScroller.ScrollableHeight;
        TranscriptScroller.ChangeView(null, scrollable, null, disableAnimation: true);

        bool moreAbove = scrollable > _lineHeightDip / 2;
        double width = TranscriptText.ActualWidth;
        double height = TranscriptText.ActualHeight;
        if (moreAbove)
        {
            double solidTop = scrollable + _lineHeightDip;
            TranscriptText.Clip = new RectangleGeometry
            {
                Rect = new Rect(0, solidTop, width, Math.Max(0, height - solidTop)),
            };
            TranscriptFadeText.Clip = new RectangleGeometry
            {
                Rect = new Rect(0, scrollable, width, _lineHeightDip),
            };
        }
        else
        {
            TranscriptText.Clip = null;
            TranscriptFadeText.Clip = new RectangleGeometry { Rect = new Rect(0, 0, 0, 0) };
        }
    }

    private void EnqueueUI(Action a)
    {
        if (DispatcherQueue.HasThreadAccess) a();
        else
        {
            DispatcherQueue.TryEnqueueObserved(
                "ui-update", "transcript-panel",
                () => a(),
                "HUD", "transcript panel action");
        }
    }

    private void OnAnimationPreferenceChanged(bool enabled) =>
        EnqueueUI(() => _fade.SetAnimationsEnabled(enabled));

    private IntPtr SubclassCallback(
        IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam,
        UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == NativeMethods.WM_DPICHANGED)
        {
            _dpiScale = Dpi.ScaleOf((uint)(wParam.ToInt32() & 0xFFFF));
        }

        // WinUI 3 reapplies WS_DLGFRAME / WS_EX_WINDOWEDGE: zero the non-client area instead of stripping the bits.
        if (uMsg == NativeMethods.WM_NCCALCSIZE)
        {
            return IntPtr.Zero;
        }
        return NativeMethods.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }
}
