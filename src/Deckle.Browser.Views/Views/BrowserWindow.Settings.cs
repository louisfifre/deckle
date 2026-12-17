using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private BrowserSettingsPage? _settingsPage;
    private bool _settingsShown;

    private BrowserSettingsContext SettingsContext => _settingsContext ??= new BrowserSettingsContext(_isPrivate, _engines, SaveEngines, _settings, SaveSettings, _history, SaveHistory, DeleteCookiesAsync, _permissions, RemovePermission);

    private BrowserSettingsContext? _settingsContext;

    private static string EnginesPath => Path.Combine(AppPaths.GetModuleDirectory("browser"), "search-engines.json");

    private static string SettingsPath => Path.Combine(AppPaths.GetModuleDirectory("browser"), "settings.json");

    private void SaveSettings()
    {
        if (!KeepsSession) return;
        try { BrowserSettingsStore.Save(_settings, SettingsPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleBrowserViewsSource.Log.SessionSaveFailed(ExceptionTypeName.Of(ex));
        }
    }

    private void ApplySettings()
    {
        _history.IsRecording = _settings.KeepHistory;
        ApplyTracking();
        ApplyScrollRules();
    }

    private void ApplyTracking()
    {
        foreach (PanelItem panel in _byId.Values)
        {
            if (panel.View?.CoreWebView2 is not { } core) continue;
            WebViewSettings.SetTracking(core, _settings.StrictTracking);
            return;
        }
    }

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
            DeckleBrowserViewsSource.Log.SessionSaveFailed(ExceptionTypeName.Of(ex));
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => ShowSettings();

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
