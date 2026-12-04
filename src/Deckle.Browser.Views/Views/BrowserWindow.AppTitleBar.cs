using Deckle.Core;
using Microsoft.UI.Windowing;
using Microsoft.Web.WebView2.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private void ConfigureAppTitleBar()
    {
        ExtendsContentIntoTitleBar = true;
        AppTitleStrip.Visibility = Visibility.Visible;
        SetTitleBar(AppTitleStrip);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        RootGrid.Loaded += (_, _) => MeasureAppTitleStrip();
    }

    private void MeasureAppTitleStrip()
    {
        int height = AppWindow.TitleBar.Height;
        if (height <= 0) return;
        AppTitleStrip.Height = height / Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
    }

    public double AppTitleStripHeightForReview => AppTitleStrip.Visibility == Visibility.Visible ? AppTitleStrip.ActualHeight : 0;

    public int AppTitleStripTextCountForReview
    {
        get
        {
            int count = 0;
            var pending = new Stack<DependencyObject>();
            pending.Push(AppTitleStrip);
            while (pending.Count > 0)
            {
                DependencyObject node = pending.Pop();
                if (node is Microsoft.UI.Xaml.Controls.TextBlock or Microsoft.UI.Xaml.Controls.Image or Microsoft.UI.Xaml.Controls.FontIcon) count++;
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) pending.Push(VisualTreeHelper.GetChild(node, i));
            }
            return count;
        }
    }

    private CaptionColour? _appTitleColour;
    private bool _appTitleColourApplied;

    private void AppTitleWire(PanelItem panel, CoreWebView2 core)
    {
        void Refresh() => _ = RefreshAppTitleColourAsync(panel, core);
        core.DOMContentLoaded += (_, _) => Refresh();
        core.NavigationCompleted += (_, _) => Refresh();
        core.SourceChanged += (_, _) => Refresh();
        core.DocumentTitleChanged += (_, _) => Refresh();
    }

    private async Task RefreshAppTitleColourAsync(PanelItem panel, CoreWebView2 core)
    {
        if (_app is null || panel != _shown) return;
        string result;
        try { result = await core.ExecuteScriptAsync(CaptionPage.ReadScript); }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            return;
        }
        if (!_captionClosed) ApplyAppTitleColour(CaptionPage.Read(result));
    }

    private void ApplyAppTitleColour(CaptionColour? colour)
    {
        if (_appTitleColourApplied && colour == _appTitleColour) return;
        _appTitleColourApplied = true;
        _appTitleColour = colour;
        AppWindowTitleBar bar = AppWindow.TitleBar;
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            var system = new Windows.UI.ViewManagement.UISettings();
            AppTitleStrip.Background = new SolidColorBrush(system.GetColorValue(Windows.UI.ViewManagement.UIColorType.Background));
            bar.ButtonForegroundColor = null;
            bar.ButtonHoverForegroundColor = null;
            bar.ButtonPressedForegroundColor = null;
            bar.ButtonInactiveForegroundColor = null;
            bar.ButtonHoverBackgroundColor = null;
            bar.ButtonPressedBackgroundColor = null;
            return;
        }
        if (colour is not { } ground)
        {
            AppTitleStrip.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            bar.ButtonForegroundColor = null;
            bar.ButtonHoverForegroundColor = null;
            bar.ButtonPressedForegroundColor = null;
            bar.ButtonInactiveForegroundColor = null;
            bar.ButtonHoverBackgroundColor = null;
            bar.ButtonPressedBackgroundColor = null;
            return;
        }
        CaptionColour foreground = ground.Foreground;
        AppTitleStrip.Background = new SolidColorBrush(Of(ground));
        bar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
        bar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
        bar.ButtonForegroundColor = Of(foreground);
        bar.ButtonHoverForegroundColor = Of(foreground);
        bar.ButtonPressedForegroundColor = Of(foreground);
        bar.ButtonInactiveForegroundColor = Of(foreground);
        bar.ButtonHoverBackgroundColor = Of(ground.Hover);
        bar.ButtonPressedBackgroundColor = Of(ground.Pressed);
    }

    private static Windows.UI.Color Of(CaptionColour colour) => Microsoft.UI.ColorHelper.FromArgb(255, colour.R, colour.G, colour.B);

    public Task RefreshAppTitleColourForReview() => _shown is { View.CoreWebView2: { } core } panel ? RefreshAppTitleColourAsync(panel, core) : Task.CompletedTask;

    public string AppTitleStripBackgroundForReview =>
        AppTitleStrip.Background is SolidColorBrush { Color: { A: > 0 } c } ? $"#{c.R:x2}{c.G:x2}{c.B:x2}" : "none";

    public string AppCaptionForegroundForReview =>
        AppWindow.TitleBar.ButtonForegroundColor is { } c ? $"#{c.R:x2}{c.G:x2}{c.B:x2}" : "default";
}
