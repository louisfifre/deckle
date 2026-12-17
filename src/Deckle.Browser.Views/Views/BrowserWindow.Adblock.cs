using System.Globalization;
using System.Text;
using System.Text.Json;
using Deckle.Browser.Adblock;
using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private static BlockerOffSites? _sharedBlockerOff;
    private BlockerOffSites? _privateBlockerOff;

    private static string BlockerOffPath => Path.Combine(AppPaths.GetModuleDirectory("browser"), "blocker-off.json");

    private BlockerOffSites BlockerOff => _isPrivate
        ? _privateBlockerOff ??= LoadBlockerOff()
        : _sharedBlockerOff ??= LoadBlockerOff();

    private static BlockerOffSites LoadBlockerOff()
    {
        BlockerOffSites sites = BlockerOffSites.Load(BlockerOffPath, out string? failure);
        if (failure is not null) DeckleBrowserViewsSource.Log.BlockerOffListFailed("load", failure);
        return sites;
    }

    private void OnSiteBlockerToggled(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.SiteBlockerToggle);
        if (sender is not ToggleSwitch toggle || _shown is not { } panel || !BlockerOff.Set(panel.PageUrl, off: !toggle.IsOn))
        {
            gesture.Outcome = "refused";
            return;
        }
        if (!_isPrivate)
        {
            try { BlockerOff.Save(BlockerOffPath); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                DeckleBrowserViewsSource.Log.BlockerOffListFailed("save", ExceptionTypeName.Of(ex));
            }
        }
        UpdateSiteButton();
        ReloadShown();
    }

    private void AdblockWire(PanelItem panel, CoreWebView2 core)
    {
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += (_, args) => OnWebResourceRequested(panel, args);
        core.DOMContentLoaded += (_, _) =>
        {
            _ = ApplyCosmeticIfMissedAsync(panel, core, panel.CosmeticTicket);
            _ = GenericHidePassAsync(panel, core, panel.CosmeticTicket);
        };
    }

    private static async Task ApplyCosmeticIfMissedAsync(PanelItem panel, CoreWebView2 core, int ticket)
    {
        try
        {
            if (ticket != panel.CosmeticTicket || panel.CosmeticScript is not { } script || core.IsSuspended) return;
            string marked = await core.ExecuteScriptAsync(CosmeticMarkCheck(ticket));
            if (marked == "true" || ticket != panel.CosmeticTicket) return;
            await core.ExecuteScriptAsync(script);
            DeckleBrowserViewsSource.Log.CosmeticScriptMissed();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
        }
    }

    private const string CosmeticMark = "Symbol.for('deckle.cosmetic.ticket')";

    internal static string CosmeticMarkCheck(int ticket) =>
        "window[" + CosmeticMark + "]===" + ticket.ToString(CultureInfo.InvariantCulture);

    private void AdblockNavigationCompleted(PanelItem panel, CoreWebView2 core)
    {
        int ticket = panel.CosmeticTicket;
        _ = GenericHidePassesAfterLoadAsync(panel, core, ticket);
    }

    private static async Task GenericHidePassesAfterLoadAsync(PanelItem panel, CoreWebView2 core, int ticket)
    {
        await GenericHidePassAsync(panel, core, ticket);
        await Task.Delay(TimeSpan.FromSeconds(2));
        await GenericHidePassAsync(panel, core, ticket);
        await Task.Delay(TimeSpan.FromSeconds(4));
        await GenericHidePassAsync(panel, core, ticket);
    }

    private const string CollectNamesScript = """
        (function(){
          var k=Symbol.for('deckle.cosmetic');
          var s=window[k]||(window[k]={c:new Set(),i:new Set()});
          var c=[],i=[],n=0,max=5000;
          var all=document.querySelectorAll('[class],[id]');
          for(var e=0;e<all.length&&n<max;e++){
            var el=all[e];
            var id=el.id;
            if(typeof id==='string'&&id&&!s.i.has(id)){s.i.add(id);i.push(id);n++;}
            var cl=el.classList;
            if(cl)for(var j=0;j<cl.length&&n<max;j++){var name=cl[j];if(!s.c.has(name)){s.c.add(name);c.push(name);n++;}}
          }
          return JSON.stringify({c:c,i:i});
        })()
        """;

    private static async Task GenericHidePassAsync(PanelItem panel, CoreWebView2 core, int ticket)
    {
        try
        {
            if (!GenericPassAllowed(panel, core, ticket, out AdblockEngine? engine, out CosmeticResources? cosmetic)) return;

            string raw = await core.ExecuteScriptAsync(CollectNamesScript);
            if (!GenericPassAllowed(panel, core, ticket, out engine, out cosmetic)) return;
            if (JsonSerializer.Deserialize<string>(raw) is not { } json) return;
            using JsonDocument names = JsonDocument.Parse(json);
            string[] classes = Strings(names.RootElement, "c");
            string[] ids = Strings(names.RootElement, "i");
            if (classes.Length == 0 && ids.Length == 0) return;

            IReadOnlyList<string> selectors = engine!.HiddenClassIdSelectors(classes, ids, cosmetic!.Exceptions);
            if (selectors.Count == 0) return;
            if (!GenericPassAllowed(panel, core, ticket, out _, out _)) return;

            string css = string.Join("\n", selectors.Select(s => s + " { display: none !important; }"));
            await core.ExecuteScriptAsync(
                "(function(){try{var s=new CSSStyleSheet();s.replaceSync(" + JsonSerializer.Serialize(css)
                + ");document.adoptedStyleSheets=[...document.adoptedStyleSheets,s];}catch(e){}})();");
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException or JsonException)
        {
        }
    }

    private static string[] Strings(JsonElement root, string key) =>
        root.TryGetProperty(key, out JsonElement array) && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToArray()
            : [];

    private static bool GenericPassAllowed(PanelItem panel, CoreWebView2 core, int ticket, out AdblockEngine? engine, out CosmeticResources? cosmetic)
    {
        engine = BrowserAdblock.Engine;
        cosmetic = panel.CosmeticResources;
        return engine is not null
            && cosmetic is { GenericHide: false }
            && ticket == panel.CosmeticTicket
            && panel.View?.CoreWebView2 == core
            && !core.IsSuspended
            && Uri.TryCreate(core.Source, UriKind.Absolute, out Uri? source)
            && source.Scheme is "http" or "https";
    }

    private void OnWebResourceRequested(PanelItem panel, CoreWebView2WebResourceRequestedEventArgs args)
    {
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        try { HandleWebResourceRequested(panel, args); }
        finally { Interlocked.Add(ref _handlerTicks, System.Diagnostics.Stopwatch.GetTimestamp() - started); }
    }

    private void HandleWebResourceRequested(PanelItem panel, CoreWebView2WebResourceRequestedEventArgs args)
    {
        BrowserActivity.Request();
        AdblockEngine? engine = BrowserAdblock.Engine;
        if (engine is null || _environment is null) return;

        string context = args.ResourceContext.ToString();
        if (RequestKind.IsNeverBlocked(context)) return;

        string url = args.Request.Uri;
        if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return;

        string source = panel.PageUrl.Length > 0 ? panel.PageUrl : url;
        if (BlockerOff.IsOff(source)) return;
        long asked = System.Diagnostics.Stopwatch.GetTimestamp();
        bool block = engine.ShouldBlock(url, source, RequestKind.ToAdblockType(context));
        Interlocked.Add(ref _engineTicks, System.Diagnostics.Stopwatch.GetTimestamp() - asked);
        if (!block) return;

        args.Response = _environment.CreateWebResourceResponse(null, 403, "Blocked", "");
        panel.BlockedCount++;
        BrowserActivity.Blocked();
    }

    private static long _handlerTicks, _engineTicks, _shieldTicks;

    private void AdblockNavigationStarting(PanelItem panel, CoreWebView2 core, Uri target, bool redirected)
    {
        if (!redirected) panel.BlockedCount = 0;
        panel.PageUrl = target.Scheme is "http" or "https" ? target.AbsoluteUri : "";
        if (_shown == panel) UpdateSiteButton();
        _ = InstallCosmeticAsync(panel, core, target, BlockerOff.IsOff(target.AbsoluteUri));
    }

    private static async Task InstallCosmeticAsync(PanelItem panel, CoreWebView2 core, Uri target, bool blockerOff)
    {
        int ticket = ++panel.CosmeticTicket;
        panel.CosmeticResources = null;
        panel.CosmeticScript = null;
        if (panel.CosmeticScriptId is { } previous)
        {
            panel.CosmeticScriptId = null;
            core.RemoveScriptToExecuteOnDocumentCreated(previous);
        }

        AdblockEngine? engine = BrowserAdblock.Engine;
        if (engine is null || blockerOff || target.Scheme is not ("http" or "https")) return;

        CosmeticResources cosmetic = engine.Cosmetic(target.AbsoluteUri);
        panel.CosmeticResources = cosmetic;
        string? script = CosmeticScript(cosmetic, ticket);
        panel.CosmeticScript = script;
        if (script is null) return;

        string id = await core.AddScriptToExecuteOnDocumentCreatedAsync(script);
        if (ticket != panel.CosmeticTicket) core.RemoveScriptToExecuteOnDocumentCreated(id);
        else panel.CosmeticScriptId = id;
    }

    internal static string? CosmeticScript(CosmeticResources cosmetic, int ticket)
    {
        if (cosmetic.HideSelectors.Count == 0 && cosmetic.InjectedScript.Length == 0) return null;

        string mark = "window[" + CosmeticMark + "]";
        var script = new StringBuilder();
        script.Append("if(").Append(CosmeticMarkCheck(ticket)).Append("){}else{")
            .Append(mark).Append('=').Append(ticket.ToString(CultureInfo.InvariantCulture)).Append(";\n");
        if (cosmetic.HideSelectors.Count > 0)
        {
            string css = string.Join("\n", cosmetic.HideSelectors.Select(s => s + " { display: none !important; }"));
            script.Append("(function(){try{var s=new CSSStyleSheet();s.replaceSync(")
                .Append(JsonSerializer.Serialize(css))
                .Append(");document.adoptedStyleSheets=[...document.adoptedStyleSheets,s];}catch(e){}})();\n");
        }
        if (cosmetic.InjectedScript.Length > 0) script.Append(cosmetic.InjectedScript).Append('\n');
        script.Append('}');
        return script.ToString();
    }

    private void UpdateSiteButton()
    {
        bool offHere = _shown is { } shown && BlockerOff.IsOff(shown.PageUrl);
        string site = _shown is { PageUrl.Length: > 0 } page ? SiteName.Display(new Uri(page.PageUrl)) : "";
        string text = site.Length == 0 ? BrowserText.Get("SiteSettings_Button") : site;
        if (offHere) text += Environment.NewLine + BrowserText.Get("Adblock_OffForSite");
        ToolTipService.SetToolTip(SiteSettingsButton, text);
        AutomationProperties.SetName(SiteSettingsButton, text);
        SiteSettingsGlyph.Glyph = (string)Application.Current.Resources[offHere ? "Icon.Browser.Shield" : "Icon.Browser.SiteSettings"];
    }

    public static void UseAdblockEngine(AdblockEngine engine) => BrowserAdblock.UseEngine(engine);

    public void SetProbeCookie(string name, string value, string domain)
    {
        CoreWebView2? core = _shown?.View?.CoreWebView2;
        if (core is null) return;
        CoreWebView2Cookie cookie = core.CookieManager.CreateCookie(name, value, domain, "/");
        cookie.IsSecure = true;
        core.CookieManager.AddOrUpdateCookie(cookie);
    }

    public (double HandlerMs, double EngineMs, double ShieldMs) AdblockCostForReview
    {
        get
        {
            static double Ms(ref long ticks) => Interlocked.Read(ref ticks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            return (Ms(ref _handlerTicks), Ms(ref _engineTicks), Ms(ref _shieldTicks));
        }
    }

    public void SetRequestFilterForReview(bool on)
    {
        CoreWebView2 core = _shown?.View?.CoreWebView2 ?? throw new InvalidOperationException("No page is shown.");
        if (on) core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        else core.RemoveWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
    }

    public int BlockedCount => _shown?.BlockedCount ?? 0;

    public string SiteButtonTooltipText => ToolTipService.GetToolTip(SiteSettingsButton) as string ?? "";

    public bool SiteButtonShowsShield => SiteSettingsGlyph.Glyph == (string)Application.Current.Resources["Icon.Browser.Shield"];

    public bool? SiteBlockerSwitchForReview
    {
        get
        {
            FillSiteSettings();
            return SiteSettingsPanel.Children.OfType<ToggleSwitch>().FirstOrDefault()?.IsOn;
        }
    }

    public string SiteSettingsTitleForReview
    {
        get
        {
            FillSiteSettings();
            return SiteSettingsPanel.Children.OfType<TextBlock>().FirstOrDefault()?.Text ?? "";
        }
    }

    public string SiteConnectionTextForReview
    {
        get
        {
            FillSiteSettings();
            return SiteSettingsPanel.Children.OfType<TextBlock>()
                .FirstOrDefault(t => Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(t) == "SiteConnection")?.Text ?? "";
        }
    }

    public bool BlockerOffForReview(string pageUrl) => BlockerOff.IsOff(pageUrl);

    public bool ToggleSiteBlockerForReview()
    {
        FillSiteSettings();
        if (SiteSettingsPanel.Children.OfType<ToggleSwitch>().FirstOrDefault() is not { } toggle) return false;
        toggle.IsOn = !toggle.IsOn;
        return true;
    }
}
