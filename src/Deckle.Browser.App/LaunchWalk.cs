using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Deckle.Browser.Views;
using Deckle.Core;
using Deckle.Hosting.SelfCheck;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.App;

// The real launch of the quality rubric's D1.1, D3.8, D6.5 and D6.7: three targets
// that share one data root, the way a person's launches do.
//
//   browser/launch-seed     the first run, on a fresh data root that the harness keeps: five tabs (one of
//                           them the cookie page, left selected) and six pinned sites, opened through the
//                           window's own paths (the New Tab control, the address field, the pinned entry),
//                           then the window closed as a person closes it, so that its Closed handler saves
//                           the session and the engine writes its cookies. The pages are written inside the
//                           data root (launch-pages), so that they outlive the run.
//   browser/launch          a launch on that data root, before any gesture: the time from the process's start
//                           to the first rendered frame that shows the window with its five tabs and six
//                           pinned sites listed (launch.jsonl, one line), then D3.8 (only the shown tab loads)
//                           and D6.7 (the cookie set before is read back) read three seconds later.
//   browser/launch-damaged  a launch after the harness damaged the session file: D6.5's first two clauses
//                           (an empty session, and the window says so); the third, the damaged file kept, is
//                           the harness's.
//
// Nothing of the walk runs before the launch's own work: no local page is navigated first. What stays as in the
// other targets: the blocker's engine is the one local rule (AdblockWalk.LocalEngine, built before the window is
// created, a few milliseconds that the launch time includes), so that no filter-list server is reached; the
// checks say so. Nothing is pressed in the launch target: it reads.
internal static class LaunchWalk
{
    public const string SeedSlug = "launch-seed";
    public const string LaunchSlug = "launch";
    public const string DamagedSlug = "launch-damaged";

    private const string Host = "launch.test";
    private const string Origin = "https://launch.test";
    private const string CookieName = "deckle_launch";
    private const string CookieAbsent = "cookie-absent";
    private const string CookiePresent = "cookie-present";
    private const int Tabs = 5;
    private const int Pinned = 6;
    private const int SettleMs = 3000;
    private const string PinnedNote = "the blocker's engine is the local rule: no filter list is fetched, so no list refresh is in these counts";

    public static bool Handles(string? only) => only is SeedSlug or LaunchSlug or DamagedSlug;

    public static async Task RunAsync(BrowserWalkContext context, string only)
    {
        try
        {
            await (only switch
            {
                SeedSlug => SeedAsync(context),
                LaunchSlug => LaunchAsync(context, damaged: false),
                _ => LaunchAsync(context, damaged: true),
            });
        }
        catch (Exception ex)
        {
            // The report keeps the message only; the frames say where (code positions, no address).
            File.WriteAllText(Path.Combine(context.OutputFolder, "launch-error.txt"), $"{ex.GetType().Name} 0x{ex.HResult:X8}{Environment.NewLine}{ex.StackTrace}");
            throw;
        }
    }

    private static string PagesFolder => Path.Combine(
        Environment.GetEnvironmentVariable(AppPaths.DataRootEnvVar) ?? throw new InvalidOperationException("no data root"),
        "launch-pages");

    // A page of the walk: visible text, a title, an icon that asks for nothing.
    private static string Page(string title, string body, string script = "") =>
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>" + title + "</title><link rel=\"icon\" href=\"data:,\">"
        + "</head><body style=\"margin:0;background:#1b4f72;color:#fff;font-family:Segoe UI,sans-serif\">"
        + "<h1 style=\"padding:48px\">" + body + "</h1>" + script + "</body></html>";

    // On load: whether the lasting cookie was there, said in the title; set (one day) when it was not.
    private const string CookieScript =
        "<script>var had=document.cookie.split('; ').some(function(c){return c.indexOf('" + CookieName + "=')===0;});"
        + "if(!had){document.cookie='" + CookieName + "=1; max-age=86400; path=/; SameSite=Lax';}"
        + "document.title=had?'" + CookiePresent + "':'" + CookieAbsent + "';</script>";

    private static void WritePages()
    {
        string folder = PagesFolder;
        Directory.CreateDirectory(folder);
        for (int i = 1; i <= Tabs - 1; i++)
            File.WriteAllText(Path.Combine(folder, $"tab{i}.html"), Page($"Launch tab {i}", $"Launch tab {i}"));
        for (int i = 1; i <= Pinned; i++)
            File.WriteAllText(Path.Combine(folder, $"pin{i}.html"), Page($"Launch pinned {i}", $"Launch pinned {i}"));
        File.WriteAllText(Path.Combine(folder, "cookie.html"), Page(CookieAbsent, "Launch cookie page", CookieScript));
    }

    private static void PinLocalEngine(BrowserWalkContext context)
    {
        var build = Stopwatch.StartNew();
        Deckle.Browser.Adblock.AdblockEngine local = AdblockWalk.LocalEngine();
        context.Measures.EngineBuildMs = build.Elapsed.TotalMilliseconds;
        context.Measures.EngineRules = AdblockWalk.LocalRule.Split((char)10, StringSplitOptions.RemoveEmptyEntries).Length;
        context.Measures.EngineSource = "local-rule";
        BrowserWindow.UseAdblockEngine(local);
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

    // ── The seed ─────────────────────────────────────────────────────────────

    private static async Task SeedAsync(BrowserWalkContext context)
    {
        string folder = context.OutputFolder;
        WritePages();
        PinLocalEngine(context);

        var browser = (BrowserWindow)context.Host.Ensure("browser");
        browser.CopyText = WalkClipboard.Record;
        OffscreenWindow.ShowInactive(browser);
        // Synchronous after the window's creation: before the first web view's core exists.
        browser.MapVirtualHost(Host, PagesFolder);
        browser.SetPaneOpen(true);

        Guid cookieTab = Guid.Empty;
        string cookieTitleAtFirstLoad = "";
        for (int n = 1; n <= Tabs; n++)
        {
            if (n > 1)
            {
                if (!browser.ClickNewTabForReview()) throw new InvalidOperationException("the New Tab control offered no invoke");
                await Until(() => browser.Session.Tabs.Count == n, 5000);
            }
            Guid id = browser.Session.SelectedId ?? Guid.Empty;
            if (!await Until(() => browser.HasWebViewForReview(id), 20000)) throw new InvalidOperationException($"tab {n} got no web view");

            bool cookie = n == Tabs;
            string file = cookie ? "cookie.html" : $"tab{n}.html";
            string url = $"{Origin}/{file}";
            if (!browser.TypeAddressForReview(url)) throw new InvalidOperationException($"the address field did not take the address of tab {n}: {browser.TypeAddressNote}");
            // The field's focus event can come after the text was set and put the page's own address back
            // (TimedWalk): set again until it holds.
            await Task.Delay(400);
            for (int again = 0; again < 5 && browser.AddressTextForReview != url; again++)
            {
                browser.TypeAddressForReview(url);
                await Task.Delay(400);
            }
            if (browser.AddressTextForReview != url) throw new InvalidOperationException($"the address field does not hold the address of tab {n} (field length {browser.AddressTextForReview.Length})");
            browser.PressEnterInAddressForReview();
            BrowserItem item = browser.Session.Find(id)!;
            string expected = cookie ? CookieAbsent : $"Launch tab {n}";
            if (!await Until(() => item.Title == expected && item.Url == url, 20000))
                throw new InvalidOperationException($"tab {n} did not show its page (title length {item.Title.Length}, url matches {item.Url == url}, url length {item.Url.Length}, address field length {browser.AddressTextForReview.Length}, completed navigations {browser.CompletedNavigationsForReview})");
            if (cookie) { cookieTab = id; cookieTitleAtFirstLoad = item.Title; }
        }

        for (int n = 1; n <= Pinned; n++) browser.AddPinnedEntryForReview(new Uri($"{Origin}/pin{n}.html"));
        if (browser.Session.SelectedId != cookieTab) throw new InvalidOperationException("the cookie page is not the selected tab");
        // Let the cookie reach the engine's store before the close.
        await Task.Delay(500);

        // The report needs a view of the target it ran: the window as the seed leaves it.
        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", SeedSlug, "The window after the seed", true, 0));

        string sessionPath = browser.SessionPath;
        // As a person closes the window: its Closed handler saves the session, the engine is let go.
        browser.Close();

        (int tabs, int pinned, int selected) = ReadSession(sessionPath);
        bool saved = tabs == Tabs && pinned == Pinned && selected == Pinned + Tabs - 1;
        // Nothing after the close may wait: the app's last window is closed, and the process ends as soon as the
        // message loop is left (the report is then saved and the run ends on this same stack, with no await). The
        // engine's exit from the root is the harness's to wait for, before the next launch.
        WalkChecks.Write(folder, "launch-seed-saved", saved && cookieTitleAtFirstLoad == CookieAbsent,
            $"session file: {tabs} tabs, {pinned} pinned, selected index {selected} (expected {Tabs}, {Pinned}, {Pinned + Tabs - 1}); "
            + $"cookie page first load said absent: {cookieTitleAtFirstLoad == CookieAbsent}; {PinnedNote}");
        if (!saved) throw new InvalidOperationException("the seed's session file does not hold what was opened");
    }

    private static (int Tabs, int Pinned, int Selected) ReadSession(string path)
    {
        if (!File.Exists(path)) return (-1, -1, -1);
        JsonNode? root = JsonNode.Parse(File.ReadAllText(path));
        return (root?["Tabs"]?.AsArray().Count ?? -1, root?["Pinned"]?.AsArray().Count ?? -1, (int?)root?["SelectedIndex"] ?? -2);
    }

    // ── The launch ───────────────────────────────────────────────────────────

    private static async Task LaunchAsync(BrowserWalkContext context, bool damaged)
    {
        string folder = context.OutputFolder;

        // The end is read on the rendering clock, as RenderedClock does it: on the UI thread, just after a frame
        // is rendered. Subscribed before the window is created, so no frame is missed.
        BrowserWindow? browser = null;
        bool shown = false;
        int frames = 0, seenTabs = 0, seenPinned = 0;
        DateTime frameUtc = default;
        long frameAt = 0;
        var frameSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnRendered(object? sender, RenderedEventArgs args)
        {
            if (frameSeen.Task.IsCompleted) return;
            frames++;
            if (!shown || browser is null) return;
            (int tabs, int pinned) = Listed(browser);
            bool holds = damaged ? tabs >= 1 : tabs == Tabs && pinned == Pinned;
            if (!holds) return;
            // The frame's instant on the Stopwatch, and the same instant on the clock of the process's start time:
            // the pair is read together, microseconds apart.
            frameAt = Stopwatch.GetTimestamp();
            frameUtc = DateTime.UtcNow;
            seenTabs = tabs;
            seenPinned = pinned;
            frameSeen.TrySetResult();
        }

        CompositionTarget.Rendered += OnRendered;
        try
        {
            PinLocalEngine(context);
            browser = (BrowserWindow)context.Host.Ensure("browser");
            browser.CopyText = WalkClipboard.Record;
            OffscreenWindow.ShowInactive(browser);
            // Synchronous, before the first web view's core exists: the cookie page's host is mapped when it loads.
            browser.MapVirtualHost(Host, PagesFolder);
            shown = true;

            await Task.WhenAny(frameSeen.Task, Task.Delay(30000));
        }
        finally
        {
            CompositionTarget.Rendered -= OnRendered;
        }
        if (!frameSeen.Task.IsCompleted)
        {
            WalkChecks.Write(folder, damaged ? "launch-damaged-window-listed" : "launch-window-listed", false,
                $"no rendered frame showed the window with its tabs listed in 30 s ({frames} frames, {Listed(browser!).Tabs} tabs, {Listed(browser!).Pinned} pinned)");
            throw new InvalidOperationException("launch: the window never listed its tabs");
        }

        if (damaged)
        {
            await DamagedChecksAsync(context, browser!);
            return;
        }

        // The process's start time is the system's creation time, on the system clock (UTC here); the frame's
        // instant was read on the same clock at the frame.
        DateTime startUtc;
        using (Process self = Process.GetCurrentProcess()) startUtc = self.StartTime.ToUniversalTime();
        double ms = Math.Round((frameUtc - startUtc).TotalMilliseconds, 1);
        string line = new JsonObject
        {
            ["ms"] = ms,
            ["frames"] = frames,
            ["tabs"] = seenTabs,
            ["pinned"] = seenPinned,
            ["frameUtc"] = frameUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            ["processStartUtc"] = startUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
        }.ToJsonString();
        await File.WriteAllTextAsync(Path.Combine(folder, "launch.jsonl"), line + Environment.NewLine);
        WalkChecks.Write(folder, "launch-window-listed", ms > 0, $"{seenTabs} tabs and {seenPinned} pinned listed at the first frame ({frames} frames), {ms.ToString("0.0", CultureInfo.InvariantCulture)} ms after the process started; {PinnedNote}");

        // Still before any gesture: three seconds, then what was loaded and what was asked.
        await Task.Delay(SettleMs);
        List<Guid> ids = [.. browser!.Session.Pinned.Select(i => i.Id), .. browser.Session.Tabs.Select(i => i.Id)];
        Guid selected = browser.Session.SelectedId ?? Guid.Empty;
        Guid[] withView = [.. ids.Where(browser.HasWebViewForReview)];
        WalkChecks.Write(folder, "d3.8-only-shown-tab-loads", ids.Count == Tabs + Pinned && withView.Length == 1 && withView[0] == selected,
            $"{ids.Count} items, {withView.Length} with a web view, the one with a web view is the selected one: {withView.Length == 1 && withView[0] == selected}");

        IReadOnlyList<EngineProcess> engine = await Task.Run(EngineProcesses.OfThisRoot);
        int renderers = engine.Count(p => p.Type == "renderer");
        string byType = string.Join(", ", engine.GroupBy(p => p.Type).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}"));
        WalkChecks.Write(folder, "d3.8-no-engine-process-for-pinned", renderers == 1,
            $"renderer processes of this data root: {renderers} (one expected, for the shown tab); all engine processes by type: {byType}; rows unreadable: {EngineProcesses.Unreadable}");

        // The cookie page asks for its own document and nothing else (its icon is a data address).
        const int pageRequests = 1;
        long requests = browser.RequestsSeenForReview;
        WalkChecks.Write(folder, "d3.8-no-request-but-lists", requests <= pageRequests,
            $"requests the engine saw: {requests}; what the shown cookie page asks for itself: {pageRequests}; {PinnedNote}");

        // D6.7: the lasting cookie set before the close, read back by the page when it loaded.
        string title = "";
        await Until(() => (title = browser.ShownTitleForReview) is CookiePresent or CookieAbsent, 10000);
        WalkChecks.Write(folder, "d6.7-cookie-read-back", title == CookiePresent,
            $"the shown cookie page says the cookie was {(title == CookiePresent ? "present" : title == CookieAbsent ? "absent" : "unread")} at load");

        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", LaunchSlug, "The window after the launch", true, 0));
    }

    // The tab lines and the pinned tiles the window has drawn: read from the visual tree through the window's
    // read-only seams (a line or a tile is drawn when its container is realized and laid out).
    private static (int Tabs, int Pinned) Listed(BrowserWindow browser)
    {
        if (browser.ContentRoot is not { IsLoaded: true, ActualWidth: > 0, ActualHeight: > 0 }) return (0, 0);
        return (browser.TabOrderForReview.Count(browser.TabLineDrawnForReview), browser.PinnedOrderForReview.Count(browser.PinnedTileDrawnForReview));
    }

    private static async Task DamagedChecksAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string folder = context.OutputFolder;
        BrowserSession session = browser.Session;
        bool blankTab = session.Tabs.Count == 0 || (session.Tabs.Count == 1 && session.Tabs[0].Url is "" or "about:blank");
        WalkChecks.Write(folder, "d6.5-empty-session", session.Pinned.Count == 0 && session.Tabs.Count <= 1 && blankTab,
            $"{session.Pinned.Count} pinned, {session.Tabs.Count} tabs after the damaged session file");

        // An InfoBar of the window, open, with a message: read in the visual tree.
        List<InfoBar> open = [.. Descendants<InfoBar>(browser.ContentRoot).Where(b => b.IsOpen && b.Visibility == Visibility.Visible)];
        List<InfoBar> saying = [.. open.Where(b => !string.IsNullOrWhiteSpace(b.Message) || !string.IsNullOrWhiteSpace(b.Title))];
        List<InfoBar> all = [.. Descendants<InfoBar>(browser.ContentRoot)];
        WalkChecks.Write(folder, "d6.5-says-so", saying.Count > 0,
            $"{all.Count} info bars in the window, {open.Count} open, {saying.Count} open with a message: [{string.Join(", ", saying.Select(b => b.Name.Length > 0 ? b.Name : "unnamed"))}]");
        await Task.Delay(2000);
        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", DamagedSlug, "The window after the damaged session file", true, 0));
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject? parent) where T : DependencyObject
    {
        if (parent is null) yield break;
        if (parent is T self) yield return self;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            foreach (T found in Descendants<T>(VisualTreeHelper.GetChild(parent, i))) yield return found;
    }
}

internal sealed record EngineProcess(int Id, string Type);

// The web engine's processes whose command line names this run's data root, by the type their command line
// gives (--type=renderer, gpu-process, utility...; the browser process has none). The command lines are read
// through WMI (Win32_Process), late-bound: no package is added for it.
internal static class EngineProcesses
{
    /// <summary>How many rows of the last read could not be read (the process ended between the list and the read).</summary>
    public static int Unreadable { get; private set; }

    public static IReadOnlyList<EngineProcess> OfThisRoot()
    {
        string root = (Environment.GetEnvironmentVariable(AppPaths.DataRootEnvVar) ?? "").TrimEnd('\\');
        var found = new List<EngineProcess>();
        Unreadable = 0;
        if (root.Length == 0) return found;
        dynamic locator = Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator")!)!;
        dynamic service = locator.ConnectServer(".", @"root\cimv2");
        dynamic rows = service.ExecQuery("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'msedgewebview2.exe'");
        foreach (dynamic row in rows)
        {
            string? commandLine;
            int processId;
            try
            {
                commandLine = row.Properties_.Item("CommandLine").Value as string;
                processId = (int)row.Properties_.Item("ProcessId").Value;
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                // The process ended between the list and the read (the engine exits as the window closes).
                Unreadable++;
                continue;
            }
            if (commandLine is null || commandLine.IndexOf(root, StringComparison.OrdinalIgnoreCase) < 0) continue;
            string type = "browser";
            int at = commandLine.IndexOf("--type=", StringComparison.Ordinal);
            if (at >= 0)
            {
                int start = at + "--type=".Length;
                int end = commandLine.IndexOf(' ', start);
                type = end < 0 ? commandLine[start..] : commandLine[start..end];
            }
            found.Add(new EngineProcess(processId, type));
        }
        return found;
    }
}
