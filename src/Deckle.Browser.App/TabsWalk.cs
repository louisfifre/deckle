using System.Diagnostics;
using System.Globalization;
using Deckle.Browser.Views;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

internal static class TabsWalk
{
    private const int PageCount = 9;

    private static readonly string[] Colours =
        ["#c0392b", "#2980b9", "#27ae60", "#8e44ad", "#d35400", "#16a085", "#2c3e50", "#b7950b", "#7f8c8d"];

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser, bool captureTabs, bool captureRail, bool loaded)
    {
        string outputFolder = context.OutputFolder;
        string measures = Path.Combine(outputFolder, "measures.txt");
        var failures = new List<string>();
        Uri[] pages;
        using (InstrumentWork.Begin())
            pages = WritePages(Path.Combine(outputFolder, "pages"));
        Guid firstTab = browser.Session.Tabs[0].Id;

        double lastMegabytes = 0;
        async Task<string> Measure(string label)
        {
            (int processes, long bytes) = await InstrumentWork.MeasureWebViewMemoryAsync(browser);
            double megabytes = bytes / (1024.0 * 1024.0);
            lastMegabytes = megabytes;
            return string.Create(CultureInfo.InvariantCulture, $"{label}: {megabytes:0.0} MB in {processes} processes");
        }

        Task Note(string line) => File.AppendAllTextAsync(measures, line + Environment.NewLine);

        browser.SuspendsHidden = false;
        var pinned = new List<Guid>();
        for (int i = 0; i < 8; i++)
        {
            Guid id = await browser.OpenTabAsync(pages[i]);
            browser.PinTab(id);
            pinned.Add(id);
        }
        browser.CloseTab(firstTab);
        foreach (Guid id in pinned) await browser.SelectAsync(id);
        Guid tab = await browser.OpenTabAsync(pages[8]);
        await Task.Delay(1500);
        await Note(await Measure("8 loaded pinned + 1 tab, none suspended"));
        context.Measures.Pinned8LoadedMb = lastMegabytes;

        browser.SuspendsHidden = true;
        await browser.SuspendHiddenAsync();
        await Task.Delay(3000);
        string suspended = await Measure("8 suspended pinned + 1 tab");
        context.Measures.Pinned8SuspendedMb = lastMegabytes;
        await Note($"{suspended} ({browser.SuspendedCount} web views suspended)");
        if (browser.SuspendedCount != 8) failures.Add($"suspension: {browser.SuspendedCount} web views suspended, 8 expected");
        context.Step("browser/tabs measured");

        var wakes = new List<double>();
        for (int i = 0; i < 3; i++)
        {
            wakes.Add(await browser.WakeAsync(pinned[i]));
            await browser.SelectAsync(tab);
            await Task.Delay(2000);
        }
        context.Measures.WakeMs = wakes.Average();
        await Note(string.Create(CultureInfo.InvariantCulture,
            $"wake one suspended pinned: {wakes.Average():0} ms (average of {string.Join(", ", wakes.Select(w => w.ToString("0", CultureInfo.InvariantCulture)))})"));
        context.Step("browser/tabs woken");

        browser.SetPaneOpen(true);
        await Task.Delay(600);
        if (captureTabs)
        {
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", "tabs", "Pinned grid and tabs", loaded, 0));
            await WindowRender.WriteAsync(context.Run, browser, "tabs");
        }
        Guid[] lines = [.. browser.Session.Tabs.Select(t => t.Id)];
        int beyondOpen = lines.Count(browser.TabLineBeyondIconForReview);
        browser.SetPaneOpen(false);
        await Task.Delay(600);
        int beyondRail = lines.Count(browser.TabLineBeyondIconForReview);
        WalkChecks.Write(outputFolder, "rail-tab-line-is-its-icon", beyondOpen > 0 && beyondRail == 0,
            $"lines={lines.Length}; beyondIconOpen={beyondOpen}; beyondIconRail={beyondRail}");
        browser.SetPaneOpen(true);
        await Task.Delay(300);
        if (captureRail)
        {
            browser.SetPaneOpen(false);
            await Task.Delay(600);
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", "tabs-rail", "Panel in its rail", loaded, 0));
            browser.SetPaneOpen(true);
            await Task.Delay(300);
        }
        context.Step("browser/tabs captured");

        browser.SaveSession();
        BrowserSession back = SessionStore.Load(browser.SessionPath);
        string[] pinnedBack = [.. back.Pinned.Select(i => FileOf(i.Url))];
        string[] tabsBack = [.. back.Tabs.Select(i => FileOf(i.Url))];
        string[] expectedPinned = [.. Enumerable.Range(1, 8).Select(n => $"page{n}.html")];
        bool restart = pinnedBack.SequenceEqual(expectedPinned) && tabsBack.SequenceEqual(["page9.html"]) && back.SelectedId is not null;
        await Note($"restart check (8 pinned and the tab, in order, selection kept): {(restart ? "pass" : "FAIL")}");
        if (!restart)
            failures.Add($"restart check: read back pinned [{string.Join(", ", pinnedBack)}] and tabs [{string.Join(", ", tabsBack)}]");

        int tabsBefore = browser.Session.Tabs.Count;
        await browser.SelectAsync(tab);
        await browser.ExecuteScriptAsync("document.querySelector('a').click()");
        await Task.Delay(1500);
        int clickOpened = browser.Session.Tabs.Count - tabsBefore;
        await Note($"link click by script (ExecuteScriptAsync counts as a click): {clickOpened} tab(s) opened");
        bool opensOneTab = clickOpened == 1;
        WalkChecks.Write(outputFolder, "popup-after-gesture-opens-one-tab", opensOneTab,
            $"tabs of the session {tabsBefore} before, {browser.Session.Tabs.Count} after the click");
        if (!opensOneTab) failures.Add($"a page's click opened {clickOpened} tabs, 1 expected");
        foreach (Guid extra in browser.Session.Tabs.Skip(tabsBefore).Select(t => t.Id).ToList()) browser.CloseTab(extra);
        await browser.SelectAsync(tab);

        await Task.Delay(6000);
        await browser.ExecuteScriptAsync("setTimeout(function () { window.open('page1.html'); }, 6000); 1");
        await Task.Delay(8000);
        bool refused = browser.Session.Tabs.Count == tabsBefore;
        await Note($"page-opened window without a click opens no tab: {(refused ? "pass" : "FAIL")}");
        WalkChecks.Write(outputFolder, "popup-without-gesture-refused", refused,
            $"tabs of the session {tabsBefore} before, {browser.Session.Tabs.Count} after the timer");
        if (!refused) failures.Add($"a page opened a tab without a click ({tabsBefore} before, {browser.Session.Tabs.Count} after)");

        if (failures.Count > 0) throw new InvalidOperationException(string.Join("; ", failures));
    }

    private static string FileOf(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ? Path.GetFileName(uri.LocalPath) : "";

    private static Uri[] WritePages(string folder)
    {
        Directory.CreateDirectory(folder);
        var uris = new Uri[PageCount];
        for (int i = 0; i < PageCount; i++)
        {
            string colour = Colours[i];
            string icon = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='32' height='32'%3E"
                + $"%3Ccircle cx='16' cy='16' r='14' fill='%23{colour[1..]}'/%3E%3C/svg%3E";
            string link = i == PageCount - 1
                ? "<p><a href=\"page1.html\" target=\"_blank\" style=\"color:#fff\">Open page 1 in a window</a></p>"
                : "";
            string html = "<!doctype html><html><head><meta charset=\"utf-8\">"
                + $"<title>Page {i + 1}</title><link rel=\"icon\" href=\"{icon}\"></head>"
                + $"<body style=\"margin:0;background:{colour};color:#fff;font-family:Segoe UI,sans-serif\">"
                + $"<h1 style=\"padding:48px\">Page {i + 1}</h1>{link}</body></html>";
            string path = Path.Combine(folder, $"page{i + 1}.html");
            File.WriteAllText(path, html);
            uris[i] = new Uri(path);
        }
        return uris;
    }
}
