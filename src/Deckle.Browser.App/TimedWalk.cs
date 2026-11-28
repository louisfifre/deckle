using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Deckle.Browser;
using Deckle.Browser.Views;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

// The timed target of the quality rubric's D1, in one launch: the gestures the
// other walks press, timed the one way the rubric reads a gesture, from the
// press of its control to the first frame the browser renders with the result,
// on the rendering clock (RenderedClock). The order is the rubric's:
//   D1.3  the thirty presses of PinnedReturnWalk, to pinned-return.jsonl as ever;
//   D1.2  five gestures that change only the shell: show-loaded-tab,
//         close-tab-shows-neighbour, panel-close and panel-open (two gestures),
//         new-empty-tab, focus-address;
//   D1.4  wake-pinned, a suspended pinned site woken by its tile;
//   D1.5  enter-to-navigation-start and D1.6 enter-to-content-shown, both ends of
//         one press of Enter;
//   D1.7  type-to-suggestions.
// Each gesture is pressed 2 times to warm up (warmup=true, left out of the
// measure) and 20 times; before each press the window rests 400 ms, and what
// sets the next press up is not timed. Every press is one line of timed.jsonl,
// the summary of each gesture goes in measures.txt.
//
// How each is pressed is said in its line's "via": a control's automation peer,
// or the handler a key runs (Enter, Escape and Ctrl+L, since the window never
// takes the keyboard and no real key is sent), or the text set as the walks type.
// Only the end of D1.5 and of D1.6 is not a rendered frame, because the rule names
// another end: the engine's NavigationStarting (D1.5, Stopwatch.GetTimestamp()),
// and the page's first contentful paint (D1.6, in epoch milliseconds).
//
// A press whose result cannot be true is recorded void=true with its reason; the
// scoring throws it away. A gesture that cannot be measured is not hidden: it
// is recorded as void, press by press, with why.
internal static class TimedWalk
{
    private const string Host = "browser.test";
    private const string Origin = "https://browser.test";
    private const int Warmups = 2;
    private const int Runs = 20;
    private const int QuietMs = 400;

    // A word the three pages' titles hold, and that no other page of the run has.
    private const string SuggestWord = "Quokka";

    private static readonly (string File, string Title, string Colour)[] Pages =
    [
        ("timed-tab-a.html", "Timed tab A", "#1b4f72"),
        ("timed-tab-b.html", "Timed tab B", "#145a32"),
        ("timed-neighbour.html", "Timed neighbour", "#4a235a"),
        ("timed-nav-a.html", "Timed navigation A", "#7b241c"),
        ("timed-nav-b.html", "Timed navigation B", "#7e5109"),
        ("timed-wake.html", "Timed wake site", "#0e6251"),
        ("timed-quokka-1.html", $"{SuggestWord} one", "#1b2631"),
        ("timed-quokka-2.html", $"{SuggestWord} two", "#283747"),
        ("timed-quokka-3.html", $"{SuggestWord} three", "#212f3d"),
    ];

    private sealed record Row(
        string Gesture, int I, DateTimeOffset PressUtc, DateTimeOffset? EndUtc, double Ms, int Frames,
        double FrameDurationMs, bool TimedOut, string Via, bool? Awake = null, bool? Asleep = null,
        bool Void = false, string VoidReason = "")
    {
        private static string Utc(DateTimeOffset? t) =>
            t is { } v ? v.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) : "";

        public bool Warmup => I <= Warmups;

        public string ToJson()
        {
            var o = new JsonObject
            {
                ["gesture"] = Gesture,
                ["i"] = I,
                ["warmup"] = Warmup,
                ["pressUtc"] = Utc(PressUtc),
                ["endUtc"] = Utc(EndUtc),
                ["ms"] = Ms,
                ["frames"] = Frames,
                ["frameDurationMs"] = FrameDurationMs,
                ["timedOut"] = TimedOut,
                ["via"] = Via,
            };
            if (Awake is { } awake) o["awake"] = awake;
            if (Asleep is { } asleep) o["asleep"] = asleep;
            o["void"] = Void;
            o["voidReason"] = VoidReason;
            return o.ToJsonString();
        }
    }

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string folder = context.OutputFolder;
        string pages = Path.Combine(folder, "pages");
        Directory.CreateDirectory(pages);
        foreach ((string file, string title, string colour) in Pages)
        {
            // Visible text, so that the page has a contentful paint (D1.6).
            await File.WriteAllTextAsync(Path.Combine(pages, file),
                $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title></head>"
                + $"<body style=\"margin:0;background:{colour};color:#fff;font-family:Segoe UI,sans-serif\">"
                + $"<h1 style=\"padding:48px\">{title}</h1><p style=\"padding:0 48px\">A local page of the timed walk.</p></body></html>");
        }
        browser.MapVirtualHost(Host, pages);
        Uri PageUri(string file) => new($"{Origin}/{file}");

        string jsonl = Path.Combine(folder, "timed.jsonl");
        string measures = Path.Combine(folder, "measures.txt");
        var all = new Dictionary<string, List<Row>>();
        var failures = new List<string>();

        async Task Record(Row row)
        {
            if (!all.TryGetValue(row.Gesture, out List<Row>? list)) all[row.Gesture] = list = [];
            list.Add(row);
            await File.AppendAllTextAsync(jsonl, row.ToJson() + Environment.NewLine);
        }

        // One press on the rendering clock, recorded. A press that offered nothing to press is void.
        async Task<Row> Timed(string gesture, int i, string via, Func<bool> press, Func<bool> holds, bool? awake = null, bool? asleep = null)
        {
            RenderedPress r = await RenderedClock.PressToFrameAsync(press, holds);
            Row row = r.Pressed
                ? new Row(gesture, i, r.PressUtc, r.FrameUtc, r.Ms, r.Frames, r.FrameDurationMs, r.TimedOut, via, awake, asleep)
                : new Row(gesture, i, r.PressUtc, null, 0, r.Frames, 0, false, via, awake, asleep, true, "the press offered nothing to press");
            await Record(row);
            return row;
        }

        // A gesture that stops on an error says so at the end; the others still run.
        async Task Isolated(string name, Func<Task> body)
        {
            context.Step($"browser/timed {name}");
            try { await body(); }
            catch (Exception ex)
            {
                failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
                context.Step($"browser/timed {name} failed ({ex.GetType().Name})");
            }
        }

        browser.SetPaneOpen(true);
        await Task.Delay(QuietMs);

        // ── D1.3: the thirty presses of the pinned-return walk ───────────────
        Guid baseTab = Guid.Empty;
        await Isolated("pinned-return", async () =>
        {
            (Guid tab, Guid site, bool answered) = await PinnedReturnWalk.PressesAsync(context, browser);
            baseTab = tab;
            // The tone stops, so that nothing plays during the rest of the run (it was muted at its view).
            await browser.SelectAsync(site);
            await browser.ExecuteScriptAsync("document.getElementById('a').pause(); 0");
            await browser.SelectAsync(tab);
            if (!answered) failures.Add("pinned-return: no press was both awake and answered");
        });
        if (baseTab == Guid.Empty) throw new InvalidOperationException("timed: the pinned-return set-up failed: " + string.Join("; ", failures));
        await WaitUntil(() => browser.ShownInTreeForReview(baseTab, Guid.Empty), 5000, "the base tab shown");

        // ── D1.2 ─────────────────────────────────────────────────────────────
        await Isolated("show-loaded-tab", async () =>
        {
            const string via = "control: the tab line's own automation peer";
            Guid a = await browser.OpenTabAsync(PageUri("timed-tab-a.html"));
            Guid b = await browser.OpenTabAsync(PageUri("timed-tab-b.html"));
            Guid shown = b, target = a;
            try
            {
            for (int i = 1; i <= Warmups + Runs; i++)
            {
                await WaitUntil(() => browser.ShownInTreeForReview(shown, target) && browser.TabLineDrawnForReview(a) && browser.TabLineDrawnForReview(b), 5000, "the tab shown, both lines drawn");
                await Task.Delay(QuietMs);
                Guid press = target, other = shown;
                // Whether the tab pressed was awake: a hidden page is suspended by the product.
                bool awake = browser.IsAwakeForReview(press);
                await Timed("show-loaded-tab", i, via, () => browser.ClickTabLineForReview(press), () => browser.ShownInTreeForReview(press, other), awake);
                (shown, target) = (target, shown);
            }
            }
            finally
            {
                // The two tabs go, whatever happened: the next gestures count on the base tab being next to the end.
                browser.CloseTab(a);
                browser.CloseTab(b);
                await browser.SelectAsync(baseTab);
            }
        });

        await Isolated("close-tab-shows-neighbour", async () =>
        {
            const string via = "control: the tab line's own close button";
            for (int i = 1; i <= Warmups + Runs; i++)
            {
                // The tab opens at the end of the list and is selected; closing it selects the tab above, the base tab.
                Guid id = await browser.OpenTabAsync(PageUri("timed-neighbour.html"));
                await WaitUntil(() => browser.ShownInTreeForReview(id, baseTab) && browser.TabLineDrawnForReview(id), 5000, "the new tab shown, its line drawn");
                await Task.Delay(QuietMs);
                bool awake = browser.IsAwakeForReview(baseTab);
                await Timed("close-tab-shows-neighbour", i, via, () => browser.ClickCloseButtonOfTabForReview(id),
                    () => browser.Session.Tabs.All(t => t.Id != id) && browser.Session.SelectedId == baseTab && browser.ShownInTreeForReview(baseTab, id), awake);
                // The press may have found no button: the tab is then closed by the set-up.
                if (browser.Session.Tabs.Any(t => t.Id == id)) browser.CloseTab(id);
                await WaitUntil(() => browser.Session.SelectedId == baseTab && browser.ShownInTreeForReview(baseTab, id), 5000, "the base tab shown again");
            }
        });

        await Isolated("panel-close-and-open", async () =>
        {
            const string via = "control: the pane toggle's own automation peer";
            for (int i = 1; i <= Warmups + Runs; i++)
            {
                if (!browser.PaneOpenForReview) browser.SetPaneOpen(true);
                await Task.Delay(QuietMs);
                await Timed("panel-close", i, via, browser.ClickPaneToggleForReview, () => !browser.PaneOpenForReview);
                await Task.Delay(QuietMs);
                await Timed("panel-open", i, via, browser.ClickPaneToggleForReview, () => browser.PaneOpenForReview);
            }
            browser.SetPaneOpen(true);
            await Task.Delay(QuietMs);
        });

        await Isolated("new-empty-tab", async () =>
        {
            const string via = "control: the New Tab line's own automation peer";
            for (int i = 1; i <= Warmups + Runs; i++)
            {
                await Task.Delay(QuietMs);
                int before = browser.Session.Tabs.Count;
                HashSet<Guid> known = [.. browser.Session.Tabs.Select(t => t.Id)];
                await Timed("new-empty-tab", i, via, browser.ClickNewTabForReview,
                    () => browser.Session.Tabs.Count == before + 1 && browser.Session.SelectedId is { } s && !known.Contains(s) && browser.TabLineDrawnForReview(s));
                // Set-up: the new tab is closed once its page is there.
                if (browser.Session.Tabs.FirstOrDefault(t => !known.Contains(t.Id)) is { } added)
                {
                    await Until(() => browser.HasWebViewForReview(added.Id), 3000);
                    await Task.Delay(200);
                    browser.CloseTab(added.Id);
                }
                await WaitUntil(() => browser.Session.Tabs.Count == before && browser.Session.SelectedId == baseTab && browser.ShownInTreeForReview(baseTab, Guid.Empty), 5000, "the new tab closed, the base tab shown");
            }
        });

        await Isolated("focus-address", async () =>
        {
            const string via = "handler: the command Ctrl+L runs (no key is sent)";
            for (int i = 1; i <= Warmups + Runs; i++)
            {
                // The focus goes back to the page as Escape's handler sends it.
                browser.PressEscapeInAddressForReview();
                bool away = await Until(() => !browser.AddressFocusedForReview, 3000);
                await Task.Delay(QuietMs);
                if (!away)
                {
                    await Record(new Row("focus-address", i, DateTimeOffset.UtcNow, null, 0, 0, 0, false, via, Void: true,
                        VoidReason: "the focus could not be moved off the address field before the press"));
                    continue;
                }
                await Timed("focus-address", i, via,
                    () => { browser.RunShortcutForReview(ShortcutCommand.FocusAddress); return true; },
                    () => browser.AddressFocusedForReview);
            }
            browser.PressEscapeInAddressForReview();
        });

        // ── D1.4 ─────────────────────────────────────────────────────────────
        await Isolated("wake-pinned", async () =>
        {
            const string via = "control: the pinned tile's own automation peer";
            Guid site = browser.AddPinnedEntryForReview(PageUri("timed-wake.html"));
            await WaitUntil(() => browser.PinnedTileDrawnForReview(site), 5000, "the pinned tile drawn");
            // Loaded once, as a restored site is when first clicked.
            if (!browser.ClickPinnedTileForReview(site)) throw new InvalidOperationException("the pinned tile offered no invoke");
            await browser.WaitAnswersForReviewAsync(site);
            for (int i = 1; i <= Warmups + Runs; i++)
            {
                await browser.SelectAsync(baseTab);
                await WaitUntil(() => browser.ShownInTreeForReview(baseTab, site), 5000, "the base tab shown");
                // The hidden page is suspended until the engine says it is.
                var clock = Stopwatch.StartNew();
                while (browser.IsAwakeForReview(site) && clock.ElapsedMilliseconds < 8000)
                {
                    // The engine refuses while the page is still the visible one; the set-up asks again.
                    try { await browser.SuspendHiddenAsync(); }
                    catch (System.Runtime.InteropServices.COMException) { }
                    await Task.Delay(100);
                }
                await Task.Delay(QuietMs);
                bool asleep = !browser.IsAwakeForReview(site);
                bool framed = false;
                Task? probe = null;
                async Task PageFramedAsync()
                {
                    try
                    {
                        await browser.CallDevToolsForReviewAsync("Runtime.evaluate",
                            "{\"expression\":\"new Promise(r => requestAnimationFrame(() => r(1)))\",\"awaitPromise\":true}");
                        framed = true;
                    }
                    catch (Exception) { }
                }
                await Timed("wake-pinned", i, via, () => browser.ClickPinnedTileForReview(site),
                    () =>
                    {
                        if (!browser.ShownInTreeForReview(site, baseTab) || !browser.IsAwakeForReview(site)) return false;
                        // Shown and resumed is not yet the page's frame: Resume() is
                        // synchronous and flips the state at once (28 November: 5 ms,
                        // the time of an awake return). The end is the first frame the
                        // shell renders after the page itself ran a frame.
                        probe ??= PageFramedAsync();
                        return framed;
                    }, asleep: asleep);
            }
            await browser.SelectAsync(baseTab);
        });

        // ── D1.5 and D1.6: both ends of one press of Enter ───────────────────
        Guid navTab = Guid.Empty;
        await Isolated("enter-to-navigation-start", async () =>
        {
            const string via5 = "handler: the Enter command (no key is sent); end: the engine's NavigationStarting, on Stopwatch.GetTimestamp()";
            const string via6 = "handler: the Enter command (no key is sent); end: the page's first-contentful-paint, in epoch ms, from the press' UtcNow";
            navTab = await browser.OpenTabAsync(PageUri("timed-nav-b.html"));
            await WaitUntil(() => browser.ShownInTreeForReview(navTab, baseTab), 5000, "the navigation tab shown");
            for (int i = 1; i <= Warmups + Runs; i++)
            {
                // Two pages in turn, so that each press navigates.
                Uri target = PageUri(i % 2 == 1 ? "timed-nav-a.html" : "timed-nav-b.html");
                if (!browser.TypeAddressForReview(target.AbsoluteUri))
                {
                    string why = $"the field did not take the address ({browser.TypeAddressNote})";
                    await Record(new Row("enter-to-navigation-start", i, DateTimeOffset.UtcNow, null, 0, 0, 0, false, via5, Void: true, VoidReason: why));
                    await Record(new Row("enter-to-content-shown", i, DateTimeOffset.UtcNow, null, 0, 0, 0, false, via6, Void: true, VoidReason: why));
                    continue;
                }
                await Task.Delay(QuietMs);
                // The field's focus event can come after the text was set and put the page's own address back: set again until it holds.
                for (int again = 0; again < 5 && browser.AddressTextForReview != target.AbsoluteUri; again++)
                {
                    browser.TypeAddressForReview(target.AbsoluteUri);
                    await Task.Delay(QuietMs);
                }

                var started = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
                using IDisposable watch = browser.WatchNavigationStartingForReview((uri, at) =>
                {
                    if (uri == target.AbsoluteUri) started.TrySetResult(at);
                }) ?? throw new InvalidOperationException("the navigation tab has no web view");
                int completed = browser.CompletedNavigationsForReview;

                long press = Stopwatch.GetTimestamp();
                DateTimeOffset pressUtc = DateTimeOffset.UtcNow;
                browser.PressEnterInAddressForReview();
                bool seen = await Task.WhenAny(started.Task, Task.Delay(RenderedClock.TimeoutMs)) == started.Task;

                double startMs = seen ? Math.Round(Stopwatch.GetElapsedTime(press, started.Task.Result).TotalMilliseconds, 1) : RenderedClock.TimeoutMs;
                await Record(new Row("enter-to-navigation-start", i, pressUtc, seen ? pressUtc.AddMilliseconds(startMs) : null,
                    startMs, 0, 0, !seen, via5, Void: seen && startMs <= 0, VoidReason: seen && startMs <= 0 ? "the start is not after the press" : ""));

                // The page's first contentful paint, read once the navigation is done.
                (double? fcpEpoch, string reason) = seen ? await ReadPaintAsync(browser, completed) : (null, "no navigation started");
                double pressEpoch = (pressUtc.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks) / (double)TimeSpan.TicksPerMillisecond;
                if (fcpEpoch is not { } fcp)
                {
                    await Record(new Row("enter-to-content-shown", i, pressUtc, null, 0, 0, 0, false, via6, Void: true, VoidReason: reason));
                    continue;
                }
                double contentMs = Math.Round(fcp - pressEpoch, 1);
                await Record(new Row("enter-to-content-shown", i, pressUtc, DateTimeOffset.UnixEpoch.AddMilliseconds(fcp), contentMs, 0, 0, false, via6,
                    Void: contentMs <= 0, VoidReason: contentMs <= 0 ? "the first contentful paint is not after the press" : ""));
            }
        });

        // ── D1.7 ─────────────────────────────────────────────────────────────
        await Isolated("type-to-suggestions", async () =>
        {
            const string via = "text set: the field's text assigned, then the suggestion handler (as the walks type)";
            if (navTab == Guid.Empty) throw new InvalidOperationException("no tab to visit the pages in");
            // Three pages visited once, so that the history holds them.
            foreach (string file in new[] { "timed-quokka-1.html", "timed-quokka-2.html", "timed-quokka-3.html" })
            {
                if (!await browser.NavigateAsync(PageUri(file))) throw new InvalidOperationException("a page to visit did not load");
                await Task.Delay(300);
            }
            for (int i = 1; i <= Warmups + Runs; i++)
            {
                // The field is emptied by Escape's handler: the focus leaves it, the list is dropped.
                browser.PressEscapeInAddressForReview();
                bool clear = await Until(() => !browser.AddressFocusedForReview && browser.SuggestionTitlesForReview.Count == 0 && !browser.SuggestionListOpenForReview, 3000);
                await Task.Delay(QuietMs);
                if (!clear)
                {
                    await Record(new Row("type-to-suggestions", i, DateTimeOffset.UtcNow, null, 0, 0, 0, false, via, Void: true,
                        VoidReason: "the field was not empty and without a list before the press"));
                    continue;
                }
                await Timed("type-to-suggestions", i, via, () => browser.TypeAddressForReview(SuggestWord),
                    () => browser.SuggestionListOpenForReview && browser.SuggestionTitlesForReview.Count >= 1);
            }
            browser.PressEscapeInAddressForReview();
        });

        if (navTab != Guid.Empty) browser.CloseTab(navTab);

        // ── The summary of each gesture ──────────────────────────────────────
        foreach ((string gesture, List<Row> rows) in all)
        {
            string line = Summary(gesture, rows);
            await File.AppendAllTextAsync(measures, line + Environment.NewLine);
            context.Step("browser/timed " + line);
        }

        // The window as the last gesture leaves it; the report needs a view of the target it ran.
        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", "timed", "The window after the timed gestures", failures.Count == 0, 0));

        if (failures.Count > 0) throw new InvalidOperationException("timed: " + string.Join(" | ", failures));
    }

    // First contentful paint of the shown page, as the page's own epoch ms: the page's
    // timeOrigin plus the paint entry's start. Waits for the navigation to complete, then
    // for the entry (the paint comes a little after the load).
    private static async Task<(double? Epoch, string Reason)> ReadPaintAsync(BrowserWindow browser, int completedBefore)
    {
        if (!await Until(() => browser.CompletedNavigationsForReview > completedBefore, 8000))
            return (null, "the navigation did not complete in 8000 ms");
        const string script = "(function(){var p=performance.getEntriesByType('paint').filter(function(e){return e.name==='first-contentful-paint';})[0];"
            + "return {o:performance.timeOrigin,f:p?p.startTime:null};})()";
        var clock = Stopwatch.StartNew();
        while (true)
        {
            string json = await browser.ExecuteScriptAsync(script);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("f", out JsonElement f) && f.ValueKind == JsonValueKind.Number
                && root.TryGetProperty("o", out JsonElement o) && o.ValueKind == JsonValueKind.Number)
                return (o.GetDouble() + f.GetDouble(), "");
            if (clock.ElapsedMilliseconds > 3000) return (null, "the page has no first-contentful-paint entry 3000 ms after its load");
            await Task.Delay(100);
        }
    }

    // p95 by rank (the value at rank ceil(0.95 n) of the runs in order), the worst and the count,
    // over the presses after the warm-up and not void; a timed-out press counts at its 3000 ms, as the scoring does.
    private static string Summary(string gesture, List<Row> rows)
    {
        Row[] runs = [.. rows.Where(r => !r.Warmup)];
        double[] ms = [.. runs.Where(r => !r.Void).Select(r => r.Ms).Order()];
        int timedOut = runs.Count(r => r.TimedOut);
        int voids = runs.Count(r => r.Void);
        string via = rows[0].Via;
        if (ms.Length == 0)
            return $"timed {gesture} (via {via}): no press measured ({runs.Length} presses, {voids} void)";
        int rank = (int)Math.Ceiling(0.95 * ms.Length);
        return string.Create(CultureInfo.InvariantCulture,
            $"timed {gesture} (via {via}): p95 {ms[rank - 1]:0.0} ms (rank {rank} of {ms.Length}), worst {ms[^1]:0.0} ms, min {ms[0]:0.0} ms; {runs.Length} presses, {timedOut} timed out, {voids} void");
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs, string what)
    {
        if (!await Until(condition, timeoutMs)) throw new TimeoutException($"{what}: not there after {timeoutMs} ms");
    }

    private static async Task<bool> Until(Func<bool> condition, int timeoutMs)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > timeoutMs) return false;
            await Task.Delay(10);
        }
        return true;
    }
}
