using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private readonly OverlappedPresenter _overlapped;
    private bool _fullScreenByKey;
    private PanelItem? _fullScreenPage;
    private bool _fullScreen;
    private Thickness _cardMargin;
    private CornerRadius _cardCorners;
    private Thickness _cardStroke;

    public Action<bool> SwitchPresenter { get; set; }

    public bool IsFullScreen => _fullScreen;

    private void SwitchPresenterOnScreen(bool fullScreen)
    {
        if (fullScreen) AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        else AppWindow.SetPresenter(_overlapped);
    }

    private void ToggleFullScreen()
    {
        using var gesture = new GestureScope(BrowserGesture.FullScreen);
        if (_fullScreen)
        {
            _fullScreenByKey = false;
            LeavePageFullScreen();
        }
        else
        {
            _fullScreenByKey = true;
        }
        ApplyFullScreen();
    }

    private void OnPageFullScreenChanged(PanelItem panel, bool contains)
    {
        if (contains && panel == _shown) _fullScreenPage = panel;
        else if (!contains && _fullScreenPage == panel) _fullScreenPage = null;
        else return;
        ApplyFullScreen();
    }

    private void LeavePageFullScreen()
    {
        if (_fullScreenPage is not { } page) return;
        _fullScreenPage = null;
        if (page.View?.CoreWebView2 is { } core)
        {
            try { _ = core.ExecuteScriptAsync("document.fullscreenElement && document.exitFullscreen()"); }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
            }
        }
        ApplyFullScreen();
    }

    private void OnFullScreenEscape()
    {
        if (_fullScreenPage is not null) LeavePageFullScreen();
    }

    private void ApplyFullScreen()
    {
        bool full = _fullScreenByKey || _fullScreenPage is not null;
        if (full == _fullScreen) return;
        if (full)
        {
            _cardMargin = PageCard.Margin;
            _cardCorners = PageCard.CornerRadius;
            _cardStroke = PageCard.BorderThickness;
        }
        if (full) ShowCaptionButtons(false);
        _fullScreen = full;
        CaptionCorner.Visibility = full || _app is not null ? Visibility.Collapsed : Visibility.Visible;
        Nav.IsPaneVisible = !full && _app is null;
        if (_app is not null) AppTitleStrip.Visibility = full ? Visibility.Collapsed : Visibility.Visible;
        PageCard.Margin = full ? new Thickness(0) : _cardMargin;
        PageCard.CornerRadius = full ? new CornerRadius(0) : _cardCorners;
        PageCard.BorderThickness = full ? new Thickness(0) : _cardStroke;
        ApplyPaneState();
        SwitchPresenter(full);
        DeckleBrowserViewsSource.Log.FullScreenChanged(full, _fullScreenPage is not null);
    }

    public bool FullScreenByPageForReview => _fullScreenPage is not null;

    public string PaneStateForReview => $"open={_pane.IsOpen}; control={Nav.IsPaneOpen}; mode={Nav.PaneDisplayMode}; address={AddressRow.Visibility}; width={PanelRoot.ActualWidth:0}";

    public bool PaneVisibleForReview => Nav.IsPaneVisible;

    public bool PageCardFlushForReview =>
        PageCard.Margin == new Thickness(0) && PageCard.CornerRadius == new CornerRadius(0) && PageCard.BorderThickness == new Thickness(0);
}
