using Deckle.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private static readonly TimeSpan CaptionLinger = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan CaptionPoll = TimeSpan.FromMilliseconds(100);

    private DispatcherQueueTimer? _captionPoll;
    private DateTime _captionLeftAt;
    private bool _captionShown = true;
    private bool? _reviewPointerInCorner;
    private bool _captionClosed;

    private int _captionWidth;
    private int _captionHeight;

    public bool CaptionButtonsShown => _captionShown;

    private void WireCaptionButtons()
    {
        _captionPoll = DispatcherQueue.CreateTimer();
        _captionPoll.Interval = CaptionPoll;
        _captionPoll.IsRepeating = true;
        _captionPoll.Tick += (_, _) => OnCaptionPoll();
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

    public void CaptionPointerForReview(bool inCorner)
    {
        _reviewPointerInCorner = inCorner;
        if (inCorner) ShowCaptionButtons(true);
    }
}
