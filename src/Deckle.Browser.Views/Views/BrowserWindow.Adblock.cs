using System.Globalization;
using System.Text;
using System.Text.Json;
using Deckle.Browser.Adblock;
using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: the ad blocker ──────────────────────────────────────────
//
// The engine is the process's (BrowserAdblock); this file hooks it to each web
// view of the window:
//   - every request a page makes, its frames' included, is put to the engine
//     (WebResourceRequested); one it blocks gets a 403 and is counted for the
//     item; the page itself (a Document request) is never blocked;
//   - at each top-level navigation the engine's cosmetic answer for the target
//     (selectors to hide, scriptlets) becomes the script run when the document
//     is created, replacing the previous navigation's.
//
// NavigationStarting offers no deferral in this SDK, so the script is added
// while the navigation starts, and nothing waits for it. The document's request
// is never held for it: the add completes only once the navigation's response
// begins (measured on real sites by NavigationSpeedWalk, 29 November 2026),
// so a hold on that request waited for an add that waited for the request, ran
// to its 500 ms limit on every page with cosmetic rules, and won no race.
//
// An add made during a navigation is not sure to reach that navigation's
// document: WebView2 applies it to future navigations once its task completes.
// A page from the cache, opened from about:blank (a new tab), is created before
// it, and its script never ran (BrowserAdblockBugNotes.md). So the script marks
// the page with its navigation's ticket and does nothing when the mark is
// already there; at DOMContentLoaded the shell reads the mark and, when it is
// missing, runs the same script in the page. Run that way it comes after the
// page's own scripts have parsed: the hiding holds from then on, and the
// scriptlets act late rather than never.
//
// Generic hiding: the engine's cosmetic answer holds the rules of the site and the
// generic ones without a class or an id, but not the generic rules keyed by a class
// or an id (##.ad-banner, ###ad-top), most of EasyList's. Those need the names the
// page uses. The panel keeps the answer of the current top-level navigation (its
// exceptions and generichide). A pass runs one fixed script that collects the class
// names and ids not yet returned (a page global under Symbol.for('deckle.cosmetic')
// remembers them, at most 5000 names a pass), asks the engine for their selectors
// and appends one constructed stylesheet with them. The page never talks to the
// shell (web messages stay off); the shell reads the page. Passes run for http and
// https top-level pages whose answer has generichide false, while an engine is in
// force: at DOMContentLoaded, at NavigationCompleted, then 2 s and 6 s after it, and
// never after. A pass belongs to its navigation (the panel's ticket): one of an old
// navigation does nothing, and none runs on a suspended view (never woken for it).
// Limit: an element added more than 6 s after the load escapes the generic rules;
// the per-site rules, which are in the document-created script, still apply to it.
//
// The person turns the blocker off for one site, and back on, with a switch in
// the site settings (BlockerOffSites): on that site no request is put to the
// engine and no cosmetic script is added, and the shield says the blocker is
// off there. The windows of the process share one list, so a choice made in
// one holds in the others and no window saves over another's. A private window
// reads the list once and keeps its own changes in memory, never saved. The
// engine's tracking prevention is the profile's, the same for every site: it
// stays on.
//
// The site button's glyph is a state, not a toggle. Nothing here logs an address.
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

    // The site settings' switch: the blocker goes off or back on for the shown
    // page's site, and the page reloads so that it shows at once.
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
                DeckleBrowserViewsSource.Log.BlockerOffListFailed("save", ex.GetType().Name);
            }
        }
        UpdateSiteButton();
        ReloadShown();
    }

    private void AdblockWire(PanelItem panel, CoreWebView2 core)
    {
        // The overload with source kinds also covers the requests of frames and
        // of workers, which the two-argument one leaves to the page's document.
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += (_, args) => OnWebResourceRequested(panel, args);
        core.DOMContentLoaded += (_, _) =>
        {
            _ = ApplyCosmeticIfMissedAsync(panel, core, panel.CosmeticTicket);
            _ = GenericHidePassAsync(panel, core, panel.CosmeticTicket);
        };
    }

    // The document-created script missed this navigation's document (its mark is absent):
    // the same script runs in the page now. It guards itself, so a second run does nothing.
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
            // The page went away: the next navigation tries again.
        }
    }

    private const string CosmeticMark = "Symbol.for('deckle.cosmetic.ticket')";

    internal static string CosmeticMarkCheck(int ticket) =>
        "window[" + CosmeticMark + "]===" + ticket.ToString(CultureInfo.InvariantCulture);

    // The page finished loading: one pass now, two later; all belong to this navigation.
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

    // Collects the names the page has not yet returned (the page remembers them), at most 5000 a pass.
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
            // The page went away or answered something else: the next pass tries again.
        }
    }

    private static string[] Strings(JsonElement root, string key) =>
        root.TryGetProperty(key, out JsonElement array) && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToArray()
            : [];

    // True while this navigation is still the panel's, the page is http(s) with generic hiding on,
    // an engine is in force and the view is awake.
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
        long started = System.Diagnostics.Stopwatch.GetTimestamp(); // instrument: read by the speed measure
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

    // What the handler cost on the interface thread since the process began, in Stopwatch ticks:
    // all of it, the engine's question (the site button no longer updates per request: its
    // third figure stays 0). Read by the speed measure.
    private static long _handlerTicks, _engineTicks, _shieldTicks;

    // A top-level navigation starts: the count restarts, and the cosmetic script
    // of the target replaces the previous one.
    private void AdblockNavigationStarting(PanelItem panel, CoreWebView2 core, Uri target, bool redirected)
    {
        // A redirect keeps the count but moves the page to the site it leads to,
        // so the site settings and their switch name the site the page lands on.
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
        // A later navigation already asked for its own script: this one is stale.
        if (ticket != panel.CosmeticTicket) core.RemoveScriptToExecuteOnDocumentCreated(id);
        else panel.CosmeticScriptId = id;
    }

    /// <summary>The script that hides the selectors (a constructed stylesheet, which needs no
    /// element of the page yet) and then runs the scriptlets, once a page: it marks the page with
    /// the navigation's ticket and does nothing when that mark is already there. Null when there
    /// is nothing to do.</summary>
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

    // ── The site button in the address field ─────────────────────────────────

    // One button for the site: its glyph is the site settings' while the blocker is on
    // for this page's site, the shield while it is off there. Its tooltip and automation
    // name say the site, and, when off, that the blocker is off. The count of blocked
    // requests is kept for the self-check only; the window never shows it.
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

    // ── For the self-check ───────────────────────────────────────────────────

    /// <summary>Puts an engine of local rules in force in place of the lists'.</summary>
    public static void UseAdblockEngine(AdblockEngine engine) => BrowserAdblock.UseEngine(engine);

    /// <summary>Sets a cookie in the shown page's profile (the by-hand probe's consent cookie).</summary>
    public void SetProbeCookie(string name, string value, string domain)
    {
        CoreWebView2? core = _shown?.View?.CoreWebView2;
        if (core is null) return;
        CoreWebView2Cookie cookie = core.CookieManager.CreateCookie(name, value, domain, "/");
        cookie.IsSecure = true;
        core.CookieManager.AddOrUpdateCookie(cookie);
    }

    /// <summary>What the request handler cost on the interface thread since the process began, in
    /// milliseconds: in all, in the engine's question, in the shield's update.</summary>
    public (double HandlerMs, double EngineMs, double ShieldMs) AdblockCostForReview
    {
        get
        {
            static double Ms(ref long ticks) => Interlocked.Read(ref ticks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            return (Ms(ref _handlerTicks), Ms(ref _engineTicks), Ms(ref _shieldTicks));
        }
    }

    /// <summary>Adds or removes the request filter of the shown page (on: every request goes through
    /// the handler, as in use; off: none does, the blocker is out of the request path).</summary>
    public void SetRequestFilterForReview(bool on)
    {
        CoreWebView2 core = _shown?.View?.CoreWebView2 ?? throw new InvalidOperationException("No page is shown.");
        if (on) core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        else core.RemoveWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
    }

    /// <summary>The requests blocked for the shown page so far.</summary>
    public int BlockedCount => _shown?.BlockedCount ?? 0;

    /// <summary>The site button's tooltip text, as a person reads it.</summary>
    public string SiteButtonTooltipText => ToolTipService.GetToolTip(SiteSettingsButton) as string ?? "";

    /// <summary>Whether the site button shows the shield (the blocker is off for this site)
    /// rather than the site settings glyph.</summary>
    public bool SiteButtonShowsShield => SiteSettingsGlyph.Glyph == (string)Application.Current.Resources["Icon.Browser.Shield"];

    /// <summary>The site settings' ad blocker switch of the shown page, as the flyout fills it
    /// when it opens; null when it offers none.</summary>
    public bool? SiteBlockerSwitchForReview
    {
        get
        {
            FillSiteSettings();
            return SiteSettingsPanel.Children.OfType<ToggleSwitch>().FirstOrDefault()?.IsOn;
        }
    }

    /// <summary>The site the site settings name, as the flyout fills it when it opens.</summary>
    public string SiteSettingsTitleForReview
    {
        get
        {
            FillSiteSettings();
            return SiteSettingsPanel.Children.OfType<TextBlock>().FirstOrDefault()?.Text ?? "";
        }
    }

    /// <summary>What the site settings say of the shown page's connection; empty when they say nothing.</summary>
    public string SiteConnectionTextForReview
    {
        get
        {
            FillSiteSettings();
            return SiteSettingsPanel.Children.OfType<TextBlock>()
                .FirstOrDefault(t => Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(t) == "SiteConnection")?.Text ?? "";
        }
    }

    /// <summary>Whether the blocker is stored off for the site of this address.</summary>
    public bool BlockerOffForReview(string pageUrl) => BlockerOff.IsOff(pageUrl);

    /// <summary>Turns that switch over, which runs what a click on it runs; false when there is none.</summary>
    public bool ToggleSiteBlockerForReview()
    {
        FillSiteSettings();
        if (SiteSettingsPanel.Children.OfType<ToggleSwitch>().FirstOrDefault() is not { } toggle) return false;
        toggle.IsOn = !toggle.IsOn;
        return true;
    }
}
