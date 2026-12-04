using Deckle.Browser.Adblock;
using Deckle.Browser.Views;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

// The ad blocker part of the Browser self-check, on local pages only. The
// engine in force is built from one local rule, ||ads.browser.test^, and not
// from the lists, so the run never reaches the network. A virtual host name
// (browser.test) is mapped to the walk's pages folder; the page asks for an
// image from ads.browser.test (not mapped: a request that is let through would
// fail to resolve, one the engine blocks never leaves the browser) and for a
// style sheet of its own host.
//
//   1. the rule blocks the image: the shown page's count reads 1, the image did
//      not load, and the style sheet did (the page reads it);
//   2. the site button's tooltip names the site and its glyph is the site settings';
//   3. the window is photographed (slug "adblock");
//   4. the converter of uBlock Origin's scriptlets runs on a tiny local module
//      written here in place of scriptlets.js: it must give back both entries
//      in the engine's resource shape, the one that requires trust with its
//      permission bit, and say how many (the figure goes in measures.txt).
internal static class AdblockWalk
{
    public const string LocalRule = "||ads.browser.test^\n127.0.0.1##.walk-ad\n##.walk-generic-ad\n##.walk-late-ad\n##.walk-excepted\nbrowser.test#@#.walk-excepted\n";
    private const string Host = "browser.test";

    private const string Page =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>blocker</title>"
        + "<link rel=\"stylesheet\" href=\"/own.css\"></head>"
        + "<body class=\"own\"><h1 style=\"padding:48px;margin:0\">This page asks for an advertisement</h1>"
        + "<img id=\"ad\" src=\"https://ads.browser.test/ad.png\" width=\"300\" height=\"120\" alt=\"\">"
        + "</body></html>";

    private const string Css = "body.own { background: #1f6f4a; color: #ffffff; font-family: Segoe UI, sans-serif; }";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser, bool capture, bool loaded)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        string pages = Path.Combine(context.OutputFolder, "pages");
        var failures = new List<string>();
        Task Note(string line) => File.AppendAllTextAsync(measures, line + Environment.NewLine);

        Directory.CreateDirectory(pages);
        await File.WriteAllTextAsync(Path.Combine(pages, "blocked.html"), Page);
        await File.WriteAllTextAsync(Path.Combine(pages, "own.css"), Css);
        browser.MapVirtualHost(Host, pages);

        bool navigated = await browser.NavigateAsync(new Uri($"https://{Host}/blocked.html"));
        await Task.Delay(1500);

        int blocked = browser.BlockedCount;
        string imageState = await browser.ExecuteScriptAsync("(function(){var i=document.getElementById('ad');return i.complete&&i.naturalWidth===0?'blocked':'loaded';})()");
        string background = await browser.ExecuteScriptAsync("getComputedStyle(document.body).backgroundColor");
        bool imageBlocked = imageState == "\"blocked\"";
        bool styleLoaded = background == "\"rgb(31, 111, 74)\"";
        await Note($"the rule ||ads.browser.test^ blocks the page's image (count {blocked}, expected 1): {(blocked == 1 ? "pass" : "FAIL")} (navigated={navigated})");
        await Note($"the image did not load: {(imageBlocked ? "pass" : "FAIL")}; the page's own style sheet did: {(styleLoaded ? "pass" : "FAIL")}");
        if (blocked != 1) failures.Add($"the blocked count read {blocked}, 1 expected");
        if (!imageBlocked) failures.Add($"the advertisement image state read {imageState}");
        if (!styleLoaded) failures.Add($"the page's own style sheet did not apply ({background})");

        string tooltip = browser.SiteButtonTooltipText;
        bool tooltipOk = tooltip == Host && !browser.SiteButtonShowsShield;
        await Note($"the site button says \"{tooltip}\" and shows the site settings glyph (expected {Host}): {(tooltipOk ? "pass" : "FAIL")}");
        if (!tooltipOk) failures.Add($"the site button's tooltip read \"{tooltip}\" (shield {browser.SiteButtonShowsShield})");

        // The site settings' switch turns the blocker off for this site alone:
        // the page reloads, its image is no longer blocked and the site button
        // shows the shield and says so; turned back on, the blocker blocks the image again.
        string connection = browser.SiteConnectionTextForReview;
        bool connectionOk = connection == "Connection is secure";
        await Note($"the site settings say the https page's connection is secure: {(connectionOk ? "pass" : "FAIL")} (\"{connection}\")");
        if (!connectionOk) failures.Add($"the site settings said \"{connection}\" of an https page");

        bool? switchOn = browser.SiteBlockerSwitchForReview;
        await Note($"the site settings show the ad blocker on for this site: {(switchOn == true ? "pass" : "FAIL")} ({switchOn?.ToString() ?? "no switch"})");
        if (switchOn != true) failures.Add($"the site settings' ad blocker switch read {switchOn?.ToString() ?? "absent"}");

        await browser.ExecuteScriptAsync(BeforeSwitchMark);
        bool reloadedOff = browser.ToggleSiteBlockerForReview() && await ReloadedAsync(browser);
        await Task.Delay(1500);
        int blockedOff = browser.BlockedCount;
        string tooltipOff = browser.SiteButtonTooltipText;
        bool offShown = browser.SiteBlockerSwitchForReview == false && tooltipOff.Contains("off", StringComparison.OrdinalIgnoreCase)
            && tooltipOff.StartsWith(Host, StringComparison.Ordinal) && browser.SiteButtonShowsShield;
        await Note($"the blocker off for this site: the page reloaded {reloadedOff}, count {blockedOff} (expected 0), the site button says \"{tooltipOff}\" with the shield: "
                   + (reloadedOff && blockedOff == 0 && offShown ? "pass" : "FAIL"));
        if (!reloadedOff || blockedOff != 0 || !offShown)
            failures.Add($"turned off for the site, the blocker still counted {blockedOff} (reloaded {reloadedOff}, site button \"{tooltipOff}\")");

        await browser.ExecuteScriptAsync(BeforeSwitchMark);
        bool reloadedOn = browser.ToggleSiteBlockerForReview() && await ReloadedAsync(browser);
        await Task.Delay(1500);
        int blockedOn = browser.BlockedCount;
        await Note($"the blocker back on for this site: the page reloaded {reloadedOn}, count {blockedOn} (expected 1): "
                   + (reloadedOn && blockedOn == 1 && browser.SiteBlockerSwitchForReview == true ? "pass" : "FAIL"));
        if (!reloadedOn || blockedOn != 1) failures.Add($"turned back on, the blocker counted {blockedOn} (reloaded {reloadedOn})");
        if (browser.SiteButtonShowsShield) failures.Add("turned back on, the site button still shows the shield");

        if (capture)
        {
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", "adblock", "A page whose advertisement the blocker stopped", loaded, 0));
        }
        context.Step("browser/adblock done");

        await ConvertFakeModuleAsync(context, browser, Note, failures);

        if (failures.Count > 0) throw new InvalidOperationException(string.Join("; ", failures));
    }

    private const string FakeModule = """
        export const builtinScriptlets = [
          { name: 'fake-trusted.js', aliases: ['ft.js'], fn: function fakeTrusted(a) { window.__fake = fakeHelper(a); }, dependencies: ['fake-helper.fn'], requiresTrust: true },
          { name: 'fake-helper.fn', fn: function fakeHelper(a) { return a; } },
        ];
        """;

    private static async Task ConvertFakeModuleAsync(BrowserWalkContext context, BrowserWindow browser, Func<string, Task> note, List<string> failures)
    {
        string folder = Path.Combine(context.OutputFolder, "ubo-fake");
        Directory.CreateDirectory(Path.Combine(folder, "js", "resources"));
        await File.WriteAllTextAsync(Path.Combine(folder, "js", "resources", "scriptlets.js"), FakeModule);

        string? json = await browser.ConvertUboResourcesAsync(folder);
        int count = 0;
        bool shaped = false;
        if (json is not null)
        {
            using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(json);
            System.Text.Json.JsonElement array = document.RootElement;
            count = array.GetArrayLength();
            if (count == 2)
            {
                System.Text.Json.JsonElement trusted = array[0];
                System.Text.Json.JsonElement helper = array[1];
                string body = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(trusted.GetProperty("content").GetString()!));
                shaped = trusted.GetProperty("name").GetString() == "fake-trusted.js"
                    && trusted.GetProperty("permission").GetInt32() == 1
                    && trusted.GetProperty("dependencies")[0].GetString() == "fake-helper.fn"
                    && trusted.GetProperty("kind").GetProperty("mime").GetString() == "application/javascript"
                    && body.Contains("fakeTrusted", StringComparison.Ordinal)
                    && !helper.TryGetProperty("permission", out _);
            }
        }
        (int _, long milliseconds) = browser.LastUboConversion;
        await note($"the converter turned a local scriptlets.js into {count} resources in {milliseconds} ms (expected 2): {(count == 2 && shaped ? "pass" : "FAIL")}");
        if (count != 2 || !shaped) failures.Add($"the converter gave {count} resources, or not in the engine's shape");
    }

    /// <summary>The engine of the walk: the local rule alone.</summary>
    public static AdblockEngine LocalEngine() => AdblockEngine.Create(LocalRule);

    // Put on the shown page before the switch turns; a fully loaded document
    // without it means the reload the switch asked for has happened.
    private const string BeforeSwitchMark = "window.__beforeSwitch = 1";

    private static async Task<bool> ReloadedAsync(BrowserWindow browser)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 8000)
        {
            if (await browser.ExecuteScriptAsync("typeof window.__beforeSwitch === 'undefined' && document.readyState === 'complete'") == "true")
                return true;
            await Task.Delay(50);
        }
        return false;
    }
}
