using Deckle.Diagnostics;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

internal static class WebViewSettings
{
    public static CoreWebView2TrackingPreventionLevel LevelFor(bool strict) =>
        strict ? CoreWebView2TrackingPreventionLevel.Strict : CoreWebView2TrackingPreventionLevel.Balanced;

    public static bool Apply(CoreWebView2 core, bool strictTracking = true)
    {
        CoreWebView2Settings settings = core.Settings;
        settings.AreHostObjectsAllowed = false;
        settings.IsWebMessageEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
#if DEBUG
        settings.AreDevToolsEnabled = true;
#else
        settings.AreDevToolsEnabled = false;
#endif
        return SetTracking(core, strictTracking);
    }

    public static bool SetTracking(CoreWebView2 core, bool strictTracking)
    {
        CoreWebView2TrackingPreventionLevel level = LevelFor(strictTracking);
        try
        {
            core.Profile.PreferredTrackingPreventionLevel = level;
            return core.Profile.PreferredTrackingPreventionLevel == level;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException
                                       or NotImplementedException or ArgumentException)
        {
            DeckleBrowserViewsSource.Log.TrackingPreventionFailed(ExceptionTypeName.Of(ex));
            return false;
        }
    }
}
