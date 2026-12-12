using Deckle.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Browser.Views;

// ─── Browser window: the caption buttons, out of sight until the corner ─────
//
// Minimize, maximize and close stay hidden and appear when the pointer reaches
// the window's top right corner, where they stand over the page card (Louis,
// 2026-11-29). Windows draws them; hidden is the title bar's Collapsed height
// option, which takes them away, and shown its Standard one, which puts them
// back with their hover, snap layouts and UI Automation. Their glyph colours
// cannot hide them: the title bar ignores a foreground colour's alpha, and a
// transparent white is drawn white (seen in the self-check of 2026-11-29).
//
// While they are hidden, a transparent zone of their size in the corner
// (CaptionCorner) takes the pointer and shows them. Once shown they are the
// non-client area's, which XAML no longer sees: a timer reads the pointer's
// position every 100 ms, and the buttons go once it has been out of their
// rectangle for a moment. The timer runs only while they are shown.
public sealed partial class BrowserWindow
{
    // How long the buttons stay once the pointer left them, and how often the
    // pointer is read while they show.
    private static readonly TimeSpan CaptionLinger = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan CaptionPoll = TimeSpan.FromMilliseconds(100);

    private DispatcherQueueTimer? _captionPoll;
    private DateTime _captionLeftAt;
    private bool _captionShown = true;
    private bool? _reviewPointerInCorner;
    private bool _captionClosed;

    // The buttons' rectangle as the title bar gave it while they showed, in
    // physical pixels from the window's top right corner.
    private int _captionWidth;
    private int _captionHeight;

    /// <summary>Whether the caption buttons are drawn now.</summary>
    public bool CaptionButtonsShown => _captionShown;

    private void WireCaptionButtons()
    {
        _captionPoll = DispatcherQueue.CreateTimer();
        _captionPoll.Interval = CaptionPoll;
        _captionPoll.IsRepeating = true;
        _captionPoll.Tick += (_, _) => OnCaptionPoll();
        // Trap: closing by the caption's own button leaves the timer running,
        // the pointer having just shown the buttons, and can leave their
        // measure queued. Either one then reads or writes the title bar of a
        // closed window, and an exception in a timer's tick or a queued call
        // ends the whole process (0xC000027B): with an app's window open,
        // closing the browser closed the app too
        // (tests/Deckle.Browser.App.Tests/BrowserWindowLifetimeBugNotes.md).
        Closed += (_, _) =>
        {
            _captionClosed = true;
            _captionPoll.Stop();
        };
        CaptionCorner.PointerEntered += OnCaptionCornerEntered;
        RootGrid.Loaded += (_, _) =>
        {
            MeasureCaptionButtons();
            ShowCaptionButtons(false);
        };
    }

    private void OnCaptionCornerEntered(object sender, PointerRoutedEventArgs e) => ShowCaptionButtons(true);

    private void ShowCaptionButtons(bool shown)
    {
        // An app's window keeps Windows' own title bar and its buttons.
        if (_app is not null || shown == _captionShown) return;
        _captionShown = shown;
        AppWindow.TitleBar.PreferredHeightOption = shown ? TitleBarHeightOption.Standard : TitleBarHeightOption.Collapsed;
        CaptionCorner.Visibility = shown || _fullScreen ? Visibility.Collapsed : Visibility.Visible;
        if (shown)
        {
            _captionLeftAt = DateTime.MaxValue;
            _captionPoll!.Start();
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!_captionClosed) MeasureCaptionButtons();
            });
        }
        else
        {
            _captionPoll!.Stop();
        }
    }

    // The title bar's insets, read while the buttons show (collapsed, they are
    // zero), give the corner zone its size.
    private void MeasureCaptionButtons()
    {
        AppWindowTitleBar bar = AppWindow.TitleBar;
        if (bar.RightInset <= 0 || bar.Height <= 0) return;
        _captionWidth = bar.RightInset;
        _captionHeight = bar.Height;
        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        CaptionCorner.Width = _captionWidth / scale;
        CaptionCorner.Height = _captionHeight / scale;
    }

    private void OnCaptionPoll()
    {
        if (PointerInCaptionButtons())
        {
            _captionLeftAt = DateTime.MaxValue;
            return;
        }
        if (_captionLeftAt == DateTime.MaxValue) _captionLeftAt = DateTime.UtcNow;
        else if (DateTime.UtcNow - _captionLeftAt >= CaptionLinger) ShowCaptionButtons(false);
    }

    private bool PointerInCaptionButtons()
    {
        if (_reviewPointerInCorner is { } review) return review;
        if (_captionWidth <= 0 || !NativeMethods.GetCursorPos(out var cursor) || !NativeMethods.GetWindowRect(_hwnd, out var window))
            return false;
        return cursor.X >= window.right - _captionWidth && cursor.X < window.right
            && cursor.Y >= window.top && cursor.Y < window.top + _captionHeight;
    }

    /// <summary>The pointer reaches the corner (true) or leaves it (false):
    /// the walk runs the corner zone's handler and stands in for the pointer's
    /// position, for want of a pointer over a window off every monitor.</summary>
    public void CaptionPointerForReview(bool inCorner)
    {
        _reviewPointerInCorner = inCorner;
        if (inCorner) ShowCaptionButtons(true);
    }
}
