using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Deckle.Browser.Views;

namespace Deckle.Browser.App;

// A one-off measure by hand, not a test, as AdblockProbe: it runs only when the
// environment variable DECKLE_BROWSER_SPEED_PAGES names a file of addresses, one a
// line (the merge gate never sets it). With the real lists loaded, it loads each
// page in three modes of the blocker, interleaved:
//   blocker         as in use: every request goes through the handler, the engine answers;
//   intercept-only  every request still goes through the handler, but no engine is in
//                   force (nothing blocked, no cosmetic script): the cost of the path alone;
//   none            no request filter and no engine: WebView2 and the shell, no blocker.
// Each page, in each mode, is loaded with the HTTP cache emptied (cold; DNS and open
// connections stay warm) and then again from the cache (warm). Round 0 warms up and
// is marked warmup=true; then DECKLE_BROWSER_SPEED_RUNS rounds (5 by default). The
// order of the modes turns at each round, so that none always runs first.
//
// A load is timed from Navigate to NavigationCompleted (hostMs, on the app's clock),
// and read in the page by Navigation Timing and the paint entries (ttfb, fcp, dcl,
// load, lcp, in ms from the navigation's start; status, the document's HTTP status as
// the page reads it (Navigation Timing's responseStatus), since a server's error page
// still loads and paints; cosmeticSheets, the constructed sheets
// of 400 rules or more that hide, which tells whether the cosmetic script ran): the same script the Edge and Zen
// runs of scripts/bench/browser-speed-reference.ps1 evaluate. The handler's own cost on the
// interface thread (all of it, the engine's question, the shield) and the requests it
// saw are read before and after. ok is NavigationCompleted's IsSuccess, false for a
// 4xx answer too (a page not found, a site's wall against robots): httpStatus and
// webError say which. One line of speed.jsonl a load; the addresses stay
// in that file, which is the maintainer's to read, never in the log.
internal static class NavigationSpeedWalk
{
    public const string PagesVariable = "DECKLE_BROWSER_SPEED_PAGES";
    public const string RunsVariable = "DECKLE_BROWSER_SPEED_RUNS";
    public const string Slug = "navigation-speed";

    private static readonly string[] Modes = ["blocker", "intercept-only", "none"];
    private static readonly TimeSpan LoadLimit = TimeSpan.FromSeconds(30);
    private const int SettleMs = 1500;

    // Kept identical to the one in browser-speed-reference.ps1: the three browsers are read alike.
    public const string MetricsScript = """
        new Promise(function(resolve){
          var nav=performance.getEntriesByType('navigation')[0]||{};
          var fcpEntry=performance.getEntriesByName('first-contentful-paint')[0];
          var lcp=null;
          try{new PerformanceObserver(function(l){var e=l.getEntries();if(e.length)lcp=e[e.length-1].startTime;}).observe({type:'largest-contentful-paint',buffered:true});}catch(e){}
          setTimeout(function(){resolve(JSON.stringify({status:nav.responseStatus||null,ttfb:nav.responseStart||null,fcp:fcpEntry?fcpEntry.startTime:null,dcl:nav.domContentLoadedEventEnd||null,load:nav.loadEventEnd||null,lcp:lcp,cosmeticSheets:(document.adoptedStyleSheets||[]).filter(function(x){return x.cssRules.length>=400&&x.cssRules[0].cssText.indexOf('display: none !important')>=0;}).length}));},100);
        })
        """;

    public static string? PagesFile => Environment.GetEnvironmentVariable(PagesVariable) is { Length: > 0 } v ? v : null;

    private static int Runs =>
        int.TryParse(Environment.GetEnvironmentVariable(RunsVariable), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0 ? n : 5;

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser, string pagesFile)
    {
        string notes = Path.Combine(context.OutputFolder, "speed.txt");
        string rows = Path.Combine(context.OutputFolder, "speed.jsonl");
        Task Note(string line) => File.AppendAllTextAsync(notes, line + Environment.NewLine);

        string[] pages = [.. File.ReadAllLines(pagesFile).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#'))];
        var wait = Stopwatch.StartNew();
        Task<bool> ready = BrowserAdblock.Ready;
        bool completed = await Task.WhenAny(ready, Task.Delay(TimeSpan.FromMinutes(3))) == ready;
        (int rules, long buildMs) = BrowserAdblock.LastBuild;
        await Note($"lists ready after {wait.Elapsed.TotalSeconds:0.0} s (completed={completed}); engine: {rules} rules built in {buildMs} ms");
        await Note($"pages: {pages.Length}; rounds: 1 warm-up + {Runs}; modes: {string.Join(", ", Modes)}");
        if (BrowserAdblock.Engine is not { } engine) throw new InvalidOperationException("No engine was built from the lists: the blocker mode cannot be measured.");
        foreach (string page in pages)
        {
            Deckle.Browser.Adblock.CosmeticResources cosmetic = engine.Cosmetic(page);
            await Note($"cosmetic answer for {page}: {cosmetic.HideSelectors.Count} selectors, injected script {cosmetic.InjectedScript.Length} characters");
        }

        bool filterOn = true;
        for (int round = 0; round <= Runs; round++)
        {
            for (int p = 0; p < pages.Length; p++)
            {
                for (int m = 0; m < Modes.Length; m++)
                {
                    string mode = Modes[(m + round + p) % Modes.Length];
                    BrowserAdblock.SuspendedForReview = mode != "blocker";
                    bool wantFilter = mode != "none";
                    if (wantFilter != filterOn)
                    {
                        browser.SetRequestFilterForReview(wantFilter);
                        filterOn = wantFilter;
                    }
                    foreach (string cache in new[] { "cold", "warm" })
                    {
                        JsonObject row = await LoadAsync(browser, pages[p], cache == "cold");
                        row["browser"] = "deckle";
                        row["mode"] = mode;
                        row["cache"] = cache;
                        row["round"] = round;
                        row["warmup"] = round == 0;
                        row["page"] = pages[p];
                        await File.AppendAllTextAsync(rows, row.ToJsonString() + Environment.NewLine);
                    }
                }
            }
            context.Step($"browser/{Slug} round {round} done");
        }
        BrowserAdblock.SuspendedForReview = false;
        if (!filterOn) browser.SetRequestFilterForReview(true);
        await Note("done");
    }

    private static async Task<JsonObject> LoadAsync(BrowserWindow browser, string page, bool cold)
    {
        var row = new JsonObject();
        try
        {
            if (cold) await browser.CallDevToolsForReviewAsync("Network.clearBrowserCache", "{}");
            await browser.NavigateAsync(new Uri("about:blank"));

            (double handler0, double engine0, double shield0) = browser.AdblockCostForReview;
            long requests0 = browser.RequestsSeenForReview;
            var clock = Stopwatch.StartNew();
            Task<bool> navigation = browser.NavigateAsync(new Uri(page));
            bool finished = await Task.WhenAny(navigation, Task.Delay(LoadLimit)) == navigation;
            row["hostMs"] = Math.Round(clock.Elapsed.TotalMilliseconds, 1);
            row["ok"] = finished && navigation.Result;
            row["timedOut"] = !finished;
            (_, int httpStatus, string webError) = browser.LastNavigationForReview;
            row["httpStatus"] = httpStatus;
            row["webError"] = webError;
            await Task.Delay(SettleMs);

            (double handler1, double engine1, double shield1) = browser.AdblockCostForReview;
            row["requests"] = browser.RequestsSeenForReview - requests0;
            row["blocked"] = browser.BlockedCount;
            row["handlerMs"] = Math.Round(handler1 - handler0, 2);
            row["engineMs"] = Math.Round(engine1 - engine0, 2);
            row["shieldMs"] = Math.Round(shield1 - shield0, 2);

            string result = await browser.CallDevToolsForReviewAsync("Runtime.evaluate",
                JsonSerializer.Serialize(new { expression = MetricsScript, awaitPromise = true, returnByValue = true }));
            if (JsonNode.Parse(result)?["result"]?["value"]?.GetValue<string>() is { } json
                && JsonNode.Parse(json) is JsonObject metrics)
            {
                foreach (string key in new[] { "status", "ttfb", "fcp", "dcl", "load", "lcp", "cosmeticSheets" })
                    row[key] = metrics[key] is JsonValue v && v.TryGetValue(out double d) ? Math.Round(d, 1) : null;
            }
        }
        catch (Exception ex)
        {
            row["ok"] = false;
            row["error"] = ex.GetType().Name;
        }
        return row;
    }
}
