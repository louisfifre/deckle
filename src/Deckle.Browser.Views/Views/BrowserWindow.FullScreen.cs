using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Deckle.Browser.Views;

// ─── Browser window: full screen ─────────────────────────────────────────────
//
// Full screen is the whole screen and the page alone: the window takes the
// full-screen presenter (no frame, no caption buttons, over the taskbar), the
// panel is hidden and the page card loses its margin, its corners and its
// stroke. Before this, a page's full screen (a video's button) only filled the
// card (Louis, 2026-11-29: "il faut que ça prenne la totalité de l'écran").
//
// Two ask for it, and the window stays in full screen while either does:
//   - F11, as in every Windows browser; F11 again leaves, whoever asked;
//   - the shown page, through the Fullscreen API (the engine's
//     ContainsFullScreenElementChanged); the page leaving it, Escape, or
//     another item shown ends the page's share.
//
// The panel is hidden with the control's IsPaneVisible. Hidden and shown
// again within one layout, the control leaves the pane as wide as its rail
// while it says open (seen in the self-check, 2026-11-29); 50 ms apart it
// comes back whole, and no person's double press is that quick. The window
// walk holds both.
//
// The presenter switch goes through a seam (SwitchPresenter): the self-check's
// window never reaches a monitor (OffscreenWindow), so its walk records the
// switch instead of covering the maintainer's screen, and checks the rest.
public sealed partial class BrowserWindow
{
    private readonly OverlappedPresenter _overlapped;
    private bool _fullScreenByKey;
    private PanelItem? _fullScreenPage;
    private bool _fullScreen;
    private Thickness _cardMargin;
    private CornerRadius _cardCorners;
    private Thickness _cardStroke;

    /// <summary>Puts the window in the full-screen presenter (true) or back in
    /// its own (false). The self-check replaces it.</summary>
    public Action<bool> SwitchPresenter { get; set; }

    /// <summary>Whether the window is in full screen.</summary>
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

    // The page's share ends: the page is asked to leave its full screen (it
    // may be the hidden one now) and the window follows.
    private void LeavePageFullScreen()
    {
        if (_fullScreenPage is not { } page) return;
        _fullScreenPage = null;
        if (page.View?.CoreWebView2 is { } core)
        {
            try { _ = core.ExecuteScriptAsync("document.fullscreenElement && document.exitFullscreen()"); }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                // The page is gone with its process: nothing to leave.
            }
        }
        ApplyFullScreen();
    }

    // Escape leaves a page's full screen, as in Edge; the key still reaches
    // the page.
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

    /// <summary>Whether the shown page holds the full screen.</summary>
    public bool FullScreenByPageForReview => _fullScreenPage is not null;

    /// <summary>The panel as the window and its control see it: the window's
    /// open state, the control's, and whether the address row shows.</summary>
    public string PaneStateForReview => $"open={_pane.IsOpen}; control={Nav.IsPaneOpen}; mode={Nav.PaneDisplayMode}; address={AddressRow.Visibility}; width={PanelRoot.ActualWidth:0}";

    /// <summary>Whether the panel is part of the window (false in full screen).</summary>
    public bool PaneVisibleForReview => Nav.IsPaneVisible;

    /// <summary>Whether the page card reaches the window's edges: no margin,
    /// no rounded corner, no stroke.</summary>
    public bool PageCardFlushForReview =>
        PageCard.Margin == new Thickness(0) && PageCard.CornerRadius == new CornerRadius(0) && PageCard.BorderThickness == new Thickness(0);
}
