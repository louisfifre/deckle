using System.Diagnostics.Tracing;
using Deckle.Diagnostics;
using Deckle.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace Deckle.Hud;

internal static class SurfaceThemeProbe
{
    public static void Emit(string surface, Window window, Brush? primary, Brush? secondary)
    {
        if (!DeckleHudSource.Log.IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle)) return;
        var root = window.Content as FrameworkElement;
        string material = window.SystemBackdrop is ActiveMicaBackdrop backdrop ? backdrop.Theme.ToString() : "";
        DeckleHudSource.Log.SurfaceTheme(
            surface,
            WindowTheme.Current == ElementTheme.Default ? "System" : WindowTheme.Current.ToString(),
            SystemAppsTheme(),
            root?.RequestedTheme.ToString() ?? "",
            root?.ActualTheme.ToString() ?? "",
            material,
            new AccessibilitySettings().HighContrast,
            Hex(primary),
            Hex(secondary));
    }

    private static string SystemAppsTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int light ? (light != 0 ? "Light" : "Dark") : "Unknown";
    }

    private static string Hex(Brush? brush) => brush switch
    {
        SolidColorBrush solid => $"#{solid.Color.A:X2}{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}",
        null => "",
        LinearGradientBrush => "gradient",
        _ => "other",
    };
}
