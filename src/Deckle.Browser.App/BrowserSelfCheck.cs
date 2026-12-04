using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using Deckle.Browser.Views;
using Deckle.Contributions;
using Deckle.Hosting.SelfCheck;
using Deckle.Vision;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

// What the self-check hands the Browser walk: the contract's three members,
// plus the run's report and capture and the host that builds the window.
internal sealed class BrowserWalkContext(
    ContributionHost host,
    SelfCheckReport report,
    InterfaceCaptureRun run,
    string outputFolder,
    string? targetView,
    Action<string> step) : IContributionWalkContext
{
    public ContributionHost Host { get; } = host;
    public SelfCheckReport Report { get; } = report;
    public InterfaceCaptureRun Run { get; } = run;
    public string OutputFolder { get; } = outputFolder;
    public string? TargetView { get; } = targetView;

    // What the whole walk measures, appended to the history at its end.
    public WalkMeasures Measures { get; } = new();

    public void Step(string state) => step(state);

    // The walk of this process reaches its context through the contract.
    public static BrowserWalkContext From(IContributionWalkContext context) =>
        (BrowserWalkContext)context;
}

// The self-check's walk of the Browser window: opened off screen, it
// navigates to a local page (a file this walk writes, never a real site),
// waits for the navigation to complete, then photographs it and measures the
// web view's memory.
//
//   window        the window as DWM composed it, panel open
//   window-rail   the same with the panel in its rail
//   page-xaml     the window's XAML content rendered by the framework
//   page-preview  the web view's own drawing (CapturePreviewAsync)
//   tabs          the window with eight pinned sites and a tab, panel open
//   tabs-rail     the same with the panel in its rail
//   permission    a site's question for the location, open
//   downloads     the downloads flyout, empty
//   adblock       a local page whose advertisement the blocker stopped
//   find          the find bar over a page that holds a word three times
//   media         the media card while a local tone plays
//   caption       the caption buttons, shown under the pointer (WindowWalk.cs)
//   fullscreen    the window in full screen (F11)
//   tab-hover     a tab's line under the pointer, its grip drawn
//   app           the local page as an installed app's window (AppWindowWalk.cs)
//   capture       the page saved as PNG, WebP and PDF, by the command and the button (CaptureWalk.cs)
//   settings      the settings page, shown in the page card (SettingsWalk.cs)
//
// The gestures walk (GesturesWalk.cs) presses the window's gestures through
// their controls and times each; at the end of a full run the measures of every
// walk are appended as one line to the history (WalkMeasures.cs).
//
// The tabs walk (TabsWalk.cs) then measures what eight suspended pinned sites
// cost, how long one takes to wake, that the session survives a restart and
// that a page cannot open a window by itself.
//
// The memory figure goes in measures.txt beside the report and in one Verbose
// log event: a count and a number, no address.
internal static class BrowserSelfCheck
{
    public static readonly string[] Slugs = ["window", "window-rail", "page-xaml", "page-preview", "tabs", "tabs-rail", "permission", "downloads", "adblock", "find", "media", "smoke", "pinned-return", "timed", LaunchWalk.SeedSlug, LaunchWalk.LaunchSlug, LaunchWalk.DamagedSlug, RestWalk.Slug, TypingWalk.Slug, "accessibility", SettingsWalk.Slug, AppWindowWalk.Slug, CaptureWalk.Slug, .. WindowWalk.Slugs];

    // The ground of the local page; the smoke looks for it in the web view's
    // own drawing, so the page and the check read the one constant.
    private const string PageGround = "#2b7a78";

    private const string PageHtml =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>Self-check page</title></head>"
        + "<body style=\"margin:0;background:" + PageGround + ";color:#ffffff;font-family:Segoe UI,sans-serif\">"
        + "<h1 style=\"margin:0;padding:48px\">Deckle Browser self-check</h1>"
        + "<p style=\"padding:0 48px\">A local page: a coloured ground and a heading.</p>"
        + "</body></html>";

    public static async Task WalkAsync(BrowserWalkContext context)
    {
        SelfCheckReport report = context.Report;
        InterfaceCaptureRun run = context.Run;
        string outputFolder = context.OutputFolder;
        string captures = Path.Combine(outputFolder, "captures");
        void Step(string name) => context.Step(name);

        string? only = context.TargetView;
        if (only is not null && !Slugs.Contains(only))
        {
            report.Views = [.. Slugs];
            return;
        }
        bool Wants(string slug) => only is null || only == slug;

        // The real launch (LaunchWalk.cs): nothing of this walk runs before it.
        if (LaunchWalk.Handles(only))
        {
            Step("browser/" + only);
            await LaunchWalk.RunAsync(context, only!);
            return;
        }

        // The blocker's engine is built from one local rule, so the run reaches
        // no list server; the probe by hand (AdblockProbe) is the one run that
        // lets the real lists load. Pinned before the window exists, which
        // would otherwise start loading them.
        string? probeUrl = AdblockProbe.Url;
        // The navigation speed measure (NavigationSpeedWalk) needs the real lists too.
        string? speedPages = NavigationSpeedWalk.PagesFile;
        if (probeUrl is null && speedPages is null)
        {
            var build = Stopwatch.StartNew();
            Deckle.Browser.Adblock.AdblockEngine local = AdblockWalk.LocalEngine();
            context.Measures.EngineBuildMs = build.Elapsed.TotalMilliseconds;
            context.Measures.EngineRules = AdblockWalk.LocalRule.Split((char)10, StringSplitOptions.RemoveEmptyEntries).Length;
            context.Measures.EngineSource = "local-rule";
            BrowserWindow.UseAdblockEngine(local);
        }

        var browser = (BrowserWindow)context.Host.Ensure("browser");
        browser.CopyText = WalkClipboard.Record;
        browser.SwitchPresenter = WindowWalk.Presenter.Record;
        OffscreenWindow.ShowInactive(browser);
        // The interface thread's stalls, from here to the end of the target (UiStallProbe.cs). Not in the rest
        // target: the probe posts to the interface thread every 10 ms, which is processor time in what it measures.
        using UiStallProbe? stallProbe = only == RestWalk.Slug || speedPages is not null ? null : UiStallProbe.Start(browser, outputFolder);
        bool loaded = await WaitUntilLoadedAsync(browser);
        using (Process self = Process.GetCurrentProcess())
            context.Measures.LaunchToWindowReadyMs = (DateTime.Now - self.StartTime).TotalMilliseconds;

        if (speedPages is not null)
        {
            // Only the speed measure: real sites, three modes of the blocker.
            Step("browser/" + NavigationSpeedWalk.Slug);
            await NavigationSpeedWalk.RunAsync(context, browser, speedPages);
            return;
        }

        if (probeUrl is not null)
        {
            // Only the probe: the other walks expect the local rule's engine.
            Step("browser/probe");
            await AdblockProbe.RunAsync(context, browser, probeUrl, loaded);
            return;
        }

        // A local page, in a folder under the output folder.
        string pages = Path.Combine(outputFolder, "pages");
        Directory.CreateDirectory(pages);
        string file = Path.Combine(pages, "index.html");
        await File.WriteAllTextAsync(file, PageHtml);

        var clock = Stopwatch.StartNew();
        bool navigated = await browser.NavigateAsync(new Uri(file));
        long loadMs = clock.ElapsedMilliseconds;
        context.Measures.LocalPageMs = clock.Elapsed.TotalMilliseconds;
        // The page reaches the screen on the frames after its completion.
        await Task.Delay(600);
        Step($"browser (navigated={navigated})");

        if (only == "smoke")
        {
            Step("browser/smoke");
            await SmokeAsync(context, browser, loaded, navigated);
            return;
        }

        if (only == "pinned-return")
        {
            Step("browser/pinned-return");
            await PinnedReturnWalk.RunAsync(context, browser);
            return;
        }

        if (only == RestWalk.Slug)
        {
            // The browser at rest, a quarter of an hour (RestWalk.cs); never part of the full run.
            Step("browser/rest");
            await RestWalk.RunAsync(context, browser);
            return;
        }

        if (only == "timed")
        {
            // The timed gestures of D1, in one launch (TimedWalk.cs).
            Step("browser/timed");
            await TimedWalk.RunAsync(context, browser);
            return;
        }

        if (Wants("window"))
        {
            report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                run, browser, "browser", "window", "Panel open", loaded && navigated, loadMs));
            Step("browser/window done");
        }

        if (Wants("window-rail"))
        {
            browser.SetPaneOpen(false);
            await Task.Delay(600);
            report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                run, browser, "browser", "window-rail", "Panel in its rail", loaded && navigated, loadMs));
            browser.SetPaneOpen(true);
            await Task.Delay(300);
            Step("browser/window-rail done");
        }

        if (Wants("page-xaml"))
        {
            SelfCheckSurface surface = new("browser", "page-xaml", "The window as the framework renders it",
                loaded, loadMs, null, 0, 0, "page-render");
            try
            {
                // The window's whole content, not CapturePageAsync: that one
                // looks for the first ScrollViewer under the element, which
                // here is the NavigationView's own pane scroller, and renders
                // that instead of the window.
                ElementImage.Result image = await InstrumentWork.CaptureWindowContentAsync(
                    browser, Path.Combine(captures, "browser-page-xaml.png"));
                string[] files = [.. image.Files.Select(f => Path.GetRelativePath(outputFolder, f))];
                surface = surface with
                {
                    Png = files[0],
                    Parts = files.Length > 1 ? files : null,
                    Width = image.Width,
                    Height = image.Height,
                };
            }
            catch (Exception ex)
            {
                surface = surface with { Error = $"{ex.GetType().Name}: {ex.Message}" };
            }
            report.Surfaces.Add(surface);
            Step("browser/page-xaml done");
        }

        if (Wants("page-preview"))
        {
            string png = Path.Combine(captures, "browser-page-preview.png");
            SelfCheckSurface surface = new("browser", "page-preview", "The page as the web view draws it",
                loaded, loadMs, null, 0, 0, "webview-preview");
            try
            {
                Directory.CreateDirectory(captures);
                await using (var stream = new FileStream(png, FileMode.Create, FileAccess.ReadWrite))
                    await InstrumentWork.CapturePagePreviewAsync(browser, stream);
                (int width, int height) = PngSize(png);
                surface = surface with
                {
                    Png = Path.GetRelativePath(outputFolder, png),
                    Width = width,
                    Height = height,
                };
            }
            catch (Exception ex)
            {
                surface = surface with { Error = $"{ex.GetType().Name}: {ex.Message}" };
            }
            report.Surfaces.Add(surface);
            Step("browser/page-preview done");
        }

        (int processes, long bytes) = await InstrumentWork.MeasureWebViewMemoryAsync(browser);
        double megabytes = bytes / (1024.0 * 1024.0);
        context.Measures.WebViewMb = megabytes;
        context.Measures.WebViewProcesses = processes;
        await File.WriteAllTextAsync(Path.Combine(outputFolder, "measures.txt"),
            string.Create(CultureInfo.InvariantCulture,
                $"web view private memory: {megabytes:0.0} MB in {processes} processes (local page loaded, navigation {loadMs} ms){Environment.NewLine}"));
        DeckleBrowserAppSource.Log.WebViewMeasured(processes, bytes);

        // The walks after this one may fail on a check; the figures they got
        // before it are kept all the same, with the outcome saying so.
        try
        {
            // Each walk in its own try: a walk that throws must not hide the
            // gates the walks after it decide, so one fault shows every other
            // result. The failures are thrown together after the last walk.
            var walkFailures = new List<Exception>();
            async Task Isolated(string name, Func<Task> walk)
            {
                try { await walk(); }
                catch (Exception ex)
                {
                    walkFailures.Add(new InvalidOperationException($"{name}: {ex.Message}", ex));
                    Step($"{name} failed ({ex.GetType().Name})");
                }
            }

            if (only is null || WindowWalk.Slugs.Contains(only))
            {
                Step("browser/window-frame");
                await Isolated("browser/window-frame", () => WindowWalk.RunAsync(context, browser, loaded));
            }

            if (only is null or AppWindowWalk.Slug)
            {
                Step("browser/app");
                await Isolated("browser/app", () => AppWindowWalk.RunAsync(context, browser, new Uri(file), loaded));
            }

            if (only is null or CaptureWalk.Slug)
            {
                Step("browser/capture");
                await Isolated("browser/capture", () => CaptureWalk.RunAsync(context, browser));
            }

            if (only is null || only is "tabs" or "tabs-rail")
            {
                Step("browser/tabs");
                await Isolated("browser/tabs", () => TabsWalk.RunAsync(context, browser, Wants("tabs"), Wants("tabs-rail"), loaded));
            }

            if (only is null or "permission" or "downloads")
            {
                Step("browser/security");
                await Isolated("browser/security", () => SecurityWalk.RunAsync(context, browser, Wants("permission"), Wants("downloads"), loaded));
            }

            if (only is null)
            {
                Step("browser/gestures");
                await Isolated("browser/gestures", () => GesturesWalk.RunAsync(context, browser));
            }

            if (only is null)
            {
                Step("browser/split");
                await Isolated("browser/split", () => SplitWalk.RunAsync(context, browser));
            }

            if (only is null or "find" or "media")
            {
                Step("browser/comfort");
                await Isolated("browser/comfort", () => ComfortWalk.RunAsync(context, browser, Wants("find"), Wants("media"), loaded));
            }

            if (only is null)
            {
                Step("browser/history");
                await Isolated("browser/history", () => HistoryWalk.RunAsync(context, browser));
            }

            if (only is null or "adblock")
            {
                Step("browser/adblock");
                await Isolated("browser/adblock", () => AdblockWalk.RunAsync(context, browser, Wants("adblock"), loaded));
                Step("browser/cosmetic-race");
                await Isolated("browser/cosmetic-race", () => CosmeticRaceWalk.RunAsync(context, browser));
                Step("browser/generic-cosmetic");
                await Isolated("browser/generic-cosmetic", () => GenericCosmeticWalk.RunAsync(context, browser));
                Step("browser/redirect");
                await Isolated("browser/redirect", () => RedirectWalk.RunAsync(context, browser));
            }

            if (only is null or TypingWalk.Slug)
            {
                Step("browser/typing");
                await Isolated("browser/typing", () => TypingWalk.RunAsync(context, browser));
            }

            if (only is null or "accessibility")
            {
                Step("browser/accessibility");
                await Isolated("browser/accessibility", () => AccessibilityWalk.RunAsync(context, browser));
            }

            if (only is null or SettingsWalk.Slug)
            {
                Step("browser/settings");
                await Isolated("browser/settings", () => SettingsWalk.RunAsync(context, browser, loaded));
            }

            if (walkFailures.Count > 0) throw new AggregateException("walks failed: " + string.Join(" | ", walkFailures.Select(f => f.Message)), walkFailures);

            context.Measures.Outcome = "passed";
        }
        finally
        {
            // A full run only: a run of one view has not measured the rest.
            if (only is null)
            {
                (long stalls, long worst) = browser.UiStallsForReview;
                context.Measures.UiStalls = stalls;
                context.Measures.WorstStallMs = worst;
                string history = context.Measures.AppendToHistory(outputFolder, DateTimeOffset.UtcNow);
                await File.AppendAllTextAsync(Path.Combine(outputFolder, "measures.txt"),
                    $"history line appended to {history}{Environment.NewLine}");
            }
        }
    }

    // The smoke of the quality rubric (point 20): the window opened and showed a
    // local page (both done above), then the New Tab line pressed through its
    // control and the added tab closed through its own close button. Each of the
    // four steps is one line of checks.jsonl; a step that fails fails the run.
    private static async Task SmokeAsync(BrowserWalkContext context, BrowserWindow browser, bool loaded, bool navigated)
    {
        string folder = context.OutputFolder;
        var failures = new List<string>();

        void Record(string name, bool holds, string detail)
        {
            WalkChecks.Write(folder, name, holds, detail);
            if (!holds) failures.Add($"{name}: {detail}");
        }

        async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs = 5000)
        {
            var clock = Stopwatch.StartNew();
            while (!condition())
            {
                if (clock.ElapsedMilliseconds > timeoutMs) return false;
                await Task.Delay(10);
            }
            return true;
        }

        Record("smoke-window-opens", loaded, loaded ? "the window loaded" : "the window did not load");
        Record("smoke-local-page-shown", navigated, navigated ? "the local page navigation succeeded" : "the local page navigation failed");

        // The page's own pixels, from the web view's drawing, which no system
        // composition touches: that the window opened and the navigation
        // completed does not say the page reached the screen.
        string pagePng = Path.Combine(folder, "captures", "browser-smoke-page.png");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(pagePng)!);
            await using (var stream = new FileStream(pagePng, FileMode.Create, FileAccess.ReadWrite))
                await InstrumentWork.CapturePagePreviewAsync(browser, stream);
            (byte[] pixels, _, _) = await InstrumentWork.ReadBgraAsync(pagePng);
            byte[] ground = Convert.FromHexString(PageGround[1..]);
            const int Tolerance = 8;
            long near = 0, total = pixels.Length / 4;
            for (int i = 0; i + 3 < pixels.Length; i += 4)
            {
                if (Math.Abs(pixels[i + 2] - ground[0]) <= Tolerance
                    && Math.Abs(pixels[i + 1] - ground[1]) <= Tolerance
                    && Math.Abs(pixels[i] - ground[2]) <= Tolerance)
                    near++;
            }
            double share = total == 0 ? 0 : (double)near / total;
            Record("smoke-page-pixels-shown", share >= 0.5, share.ToString("0.0000", CultureInfo.InvariantCulture));
        }
        catch (Exception ex)
        {
            Record("smoke-page-pixels-shown", false, $"{ex.GetType().Name}: {ex.Message}");
        }

        int before = browser.Session.Tabs.Count;
        bool pressed = browser.ClickNewTabForReview();
        bool added = pressed && await WaitUntil(() => browser.Session.Tabs.Count == before + 1);
        Record("smoke-new-tab-line-adds-tab", added, $"invoked={pressed}, tabs {before} then {browser.Session.Tabs.Count}");

        if (added)
        {
            Guid tab = browser.Session.SelectedId ?? Guid.Empty;
            // The new line's container and its button are realized on a later
            // layout pass: the press is tried again until the button is there.
            bool closePressed = false;
            await WaitUntil(() => closePressed = browser.ClickCloseButtonOfTabForReview(tab));
            bool closed = closePressed && await WaitUntil(() => browser.Session.Tabs.Count == before);
            Record("smoke-tab-close-button-closes-tab", closed, $"invoked={closePressed}, tabs {before + 1} then {browser.Session.Tabs.Count}");
        }
        else
        {
            Record("smoke-tab-close-button-closes-tab", false, "no tab was added to close");
        }

        // The window as the walk leaves it: the local page, the added tab closed.
        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", "smoke", "The window with the local page, after the smoke", loaded && navigated && failures.Count == 0, 0));

        if (failures.Count > 0) throw new InvalidOperationException("smoke: " + string.Join("; ", failures));
    }

    // The width and height an IHDR chunk gives, in the first 24 bytes of a PNG.
    private static (int Width, int Height) PngSize(string path)
    {
        Span<byte> head = stackalloc byte[24];
        using FileStream stream = File.OpenRead(path);
        return stream.Read(head) == 24
            ? (BinaryPrimitives.ReadInt32BigEndian(head[16..]), BinaryPrimitives.ReadInt32BigEndian(head[20..]))
            : (0, 0);
    }
}
