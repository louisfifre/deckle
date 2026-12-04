using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: the Settings ────────────────────────────────────────────
//
// The foot's settings button (and the rail's, the same button) shows the
// settings page in the page card, in place of the web page, while the panel
// stays; no second window. The button shows as selected while they show, and
// no tab or pinned site does: choosing any of them leaves the settings. The web
// pages are only hidden, never closed or navigated.
//
// The page is made on its first showing. A private window shows the same
// settings and writes nothing to disk.
public sealed partial class BrowserWindow
{
    private BrowserSettingsPage? _settingsPage;
    private bool _settingsShown;

    private BrowserSettingsContext SettingsContext => _settingsContext ??= new BrowserSettingsContext(_isPrivate, _engines, SaveEngines, _settings, SaveSettings, _history, SaveHistory, DeleteCookiesAsync, _permissions, RemovePermission);

    private BrowserSettingsContext? _settingsContext;

    // The search engines: the person's, read from the module's folder. A private window reads
    // them (its default engine is the person's) but keeps its own changes in memory.
    private static string EnginesPath => Path.Combine(AppPaths.GetModuleDirectory("browser"), "search-engines.json");

    private static string SettingsPath => Path.Combine(AppPaths.GetModuleDirectory("browser"), "settings.json");

    // The person's settings are written when a gesture ends; a private window changes its own copy only.
    private void SaveSettings()
    {
        if (!KeepsSession) return;
        try { BrowserSettingsStore.Save(_settings, SettingsPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleBrowserViewsSource.Log.SessionSaveFailed(ex.GetType().Name);
        }
    }

    // What a value of the settings changes in the window: history recorded or not.
    private void ApplySettings()
    {
        _history.IsRecording = _settings.KeepHistory;
        ApplyTracking();
        ApplyScrollRules();
    }

    // Tracking protection goes to the profile at once: one web view of it is enough, all follow.
    // A view made later takes the level as it starts (WebViewSettings.Apply).
    private void ApplyTracking()
    {
        foreach (PanelItem panel in _byId.Values)
        {
            if (panel.View?.CoreWebView2 is not { } core) continue;
            WebViewSettings.SetTracking(core, _settings.StrictTracking);
            return;
        }
    }

    // Deletes the cookies of the window's profile: a private window's own, in memory, or the person's.
    // False when no web view exists yet to ask the profile through.
    private async Task<bool> DeleteCookiesAsync()
    {
        CoreWebView2? core = _byId.Values.Select(p => p.View?.CoreWebView2).FirstOrDefault(c => c is not null);
        if (core is null) return false;
        try
        {
            await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.Cookies);
            return true;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            return false;
        }
    }

    private void SaveEngines()
    {
        if (!KeepsSession) return;
        try { SearchEnginesStore.Save(_engines, EnginesPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleBrowserViewsSource.Log.SessionSaveFailed(ex.GetType().Name);
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => ShowSettings();

    /// <summary>Shows the settings in the page card. Does nothing while they show.</summary>
    public void ShowSettings()
    {
        using var gesture = new GestureScope(BrowserGesture.SettingsOpen);
        if (_settingsShown) return;
        CloseFind();
        if (_settingsPage is null)
        {
            _settingsPage = new BrowserSettingsPage();
            _settingsPage.Bind(SettingsContext);
            Grid.SetRow(_settingsPage, 1);
            PageCardGrid.Children.Insert(PageCardGrid.Children.IndexOf(PageHost) + 1, _settingsPage);
        }
        _settingsPage.Refresh();
        _settingsShown = true;
        PageHost.Visibility = Visibility.Collapsed;
        NoticeBar.Visibility = Visibility.Collapsed;
        _settingsPage.Visibility = Visibility.Visible;
        SettingsButton.Background = (Brush)SettingsButton.Resources["SettingsSelectedBrush"];
        SyncSelectionUi();
    }

    // The page behind comes back. Called wherever a tab or a pinned site is chosen.
    private void LeaveSettings()
    {
        if (!_settingsShown) return;
        _settingsShown = false;
        PageHost.Visibility = Visibility.Visible;
        NoticeBar.Visibility = Visibility.Visible;
        if (_settingsPage is not null) _settingsPage.Visibility = Visibility.Collapsed;
        SettingsButton.ClearValue(Control.BackgroundProperty);
    }
}
