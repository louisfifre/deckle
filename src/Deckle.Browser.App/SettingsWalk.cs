using System.Diagnostics;
using Deckle.Browser;
using Deckle.Browser.Views;
using Deckle.Core;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

// The browser's Settings, on local pages only (the virtual host browser.test mapped to the
// walk's pages folder). The walk presses the settings button through its own automation peer,
// reads the sections, then goes through each setting the way a person does, every control
// reached through its UI Automation peer:
//
//   search     add the engine "Example" (https://example.com/?q=%s), see a refused one answered under
//              the field, make Example the default, read the address the field builds for "two words",
//              remove it (the default falls back to Google)
//   history    turn "Keep history" off, visit a page, see nothing recorded, turn it on, visit another,
//              see it recorded; clear (the confirmed action, see below)
//   cookies    a page sets a cookie, "Delete cookies" (confirmed action) takes it away and says so
//   tracking   turn protection off and read the profile's level (Balanced), on again (Strict)
//   leaving    select the tab: the settings give the page card back
//
// Not pressed through the control: the confirmation dialogs of "Clear history" and "Delete cookies".
// The walk runs what the confirmed button runs ("via the confirmed action"), and only when the
// browser's data root is the self-check's own (the environment names it, and the window must keep
// its files under it): a walk never deletes a person's data. No key is pressed.
internal static class SettingsWalk
{
    public const string Slug = "settings";

    private const string Host = "browser.test";

    private static string Page(string title) =>
        $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title></head>"
        + $"<body style=\"font-family:Segoe UI,sans-serif\"><h1>{title}</h1></body></html>";

    private const string GeolocationPage =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>asking</title></head>"
        + "<body style=\"font-family:Segoe UI,sans-serif\"><h1>Asks for the location</h1>"
        + "<script>navigator.geolocation.getCurrentPosition("
        + "function () { document.title = 'allowed'; },"
        + "function (e) { document.title = 'denied:' + e.code; });</script></body></html>";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser, bool loaded)
    {
        string folder = context.OutputFolder;
        string measures = Path.Combine(folder, "measures.txt");
        string pages = Path.Combine(folder, "pages");
        Directory.CreateDirectory(pages);
        await File.WriteAllTextAsync(Path.Combine(pages, "settings-off.html"), Page("Settings visit off"));
        await File.WriteAllTextAsync(Path.Combine(pages, "settings-on.html"), Page("Settings visit on"));
        await File.WriteAllTextAsync(Path.Combine(pages, "settings-cookie.html"), Page("Settings cookie"));
        await File.WriteAllTextAsync(Path.Combine(pages, "settings-geo.html"), GeolocationPage);
        await File.WriteAllTextAsync(Path.Combine(pages, "settings-scroll.html"),
            "<!doctype html><html><head><meta charset=\"utf-8\"><title>Settings scroll</title></head>"
            + "<body style=\"margin:0\"><div style=\"height:6000px\"></div>"
            + "<button id=\"b\" style=\"position:fixed;top:0;left:0\" onclick=\"window.scrollTo({top:2000,behavior:'smooth'});window.__after=window.scrollY;\">Scroll</button></body></html>");
        await File.WriteAllTextAsync(Path.Combine(pages, "settings-external.html"),
            "<!doctype html><html><head><meta charset=\"utf-8\"><title>Settings external</title></head>"
            + "<body><a id=\"m\" href=\"mailto:someone@example.com\">Write</a></body></html>");
        browser.MapVirtualHost(Host, pages);

        var failures = new List<string>();
        void Record(string name, bool holds, string detail)
        {
            WalkChecks.Write(folder, name, holds, detail);
            File.AppendAllText(measures, $"settings {name}: {(holds ? "pass" : "FAIL")} ({detail}){Environment.NewLine}");
            if (!holds) failures.Add($"{name}: {detail}");
        }

        static async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs = 5000)
        {
            var clock = Stopwatch.StartNew();
            while (!condition())
            {
                if (clock.ElapsedMilliseconds > timeoutMs) return false;
                await Task.Delay(25);
            }
            return true;
        }

        // The data root is the self-check's own: the environment names it, and it is what every file of the window sits under.
        string? root = Environment.GetEnvironmentVariable(AppPaths.DataRootEnvVar);
        bool ownRoot = !string.IsNullOrWhiteSpace(root)
            && Path.GetFullPath(browser.HistoryPathForReview).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        Record("settings-data-root-is-the-self-checks", ownRoot, ownRoot ? "true" : "false");
        if (!ownRoot) throw new InvalidOperationException("the browser's data is not under the self-check's root: the settings walk deletes data and stops here");

        Guid tab = browser.Session.SelectedId ?? throw new InvalidOperationException("no tab is shown");
        context.Step("browser/settings open");

        // ── Open through the button, read the sections ──────────────────────────
        bool pressed = browser.OpenSettingsForReview();
        bool shown = pressed && await WaitUntil(() => browser.SettingsShownForReview);
        await Task.Delay(600);
        Record("settings-open-by-the-button", shown && browser.SettingsButtonSelectedForReview && browser.PageHostHiddenForReview,
            $"pressed={pressed}; shown={browser.SettingsShownForReview}; button selected={browser.SettingsButtonSelectedForReview}; page host hidden={browser.PageHostHiddenForReview}");
        IReadOnlyList<string> titles = browser.SettingsSectionTitlesForReview;
        Record("settings-sections", titles.SequenceEqual(["Search", "History", "Privacy", "Sites", "Permissions", "Shortcuts", "Apps"]), $"sections={titles.Count}: {string.Join(", ", titles)}");
        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", Slug, "The settings", loaded, 0));

        // ── Search engines ───────────────────────────────────────────────────────
        SearchEngineProblem refused = browser.AddSearchEngineForReview("Bad", "http://example.com/?q=%s");
        string said = browser.SearchEngineErrorForReview;
        Record("settings-search-refuses-http", refused == SearchEngineProblem.AddressNotHttps && said.Length > 0, $"problem={refused}; said under the field={said.Length > 0}");
        refused = browser.AddSearchEngineForReview("Bad", "https://example.com/search");
        Record("settings-search-refuses-no-words", refused == SearchEngineProblem.AddressWithoutWords && browser.SearchEngineErrorForReview.Length > 0, $"problem={refused}");

        SearchEngineProblem added = browser.AddSearchEngineForReview("Example", "https://example.com/?q=%s");
        (IReadOnlyList<string> cards, IReadOnlyList<string> choices, string? selected) = browser.SearchEnginesShownForReview;
        Record("settings-search-add", added == SearchEngineProblem.None && cards.Contains("Example") && choices.Contains("Example") && selected == "Google",
            $"problem={added}; cards={cards.Count}; choices={choices.Count}; default={selected}");
        bool chosen = browser.ChooseSearchEngineForReview("Example");
        Uri? built = browser.AddressForReview("two words");
        Record("settings-search-default-builds-the-address", chosen && built == new Uri("https://example.com/?q=two%20words"), $"chosen={chosen}; built host={built?.Host}; query={built?.Query}");
        bool removed = browser.RemoveSearchEngineForReview("Example");
        (cards, choices, selected) = browser.SearchEnginesShownForReview;
        built = browser.AddressForReview("two words");
        Record("settings-search-remove", removed && !cards.Contains("Example") && selected == "Google" && built?.Host == "www.google.com",
            $"removed={removed}; cards={cards.Count}; default={selected}; built host={built?.Host}");
        context.Step("browser/settings search");

        // ── History: keep off, a visit, nothing recorded ─────────────────────────
        bool off = browser.KeepHistoryForReview(false);
        int before = browser.HistoryCountForReview;
        bool navigated = await browser.NavigateAsync(new Uri($"https://{Host}/settings-off.html"));
        await Task.Delay(600);
        bool unchanged = browser.HistoryCountForReview == before && browser.SuggestForReview("Settings visit off").Count == 0;
        Record("settings-history-off-records-nothing", off && navigated && !browser.HistoryKeptForReview && unchanged,
            $"switched={off}; navigated={navigated}; count {before} -> {browser.HistoryCountForReview}");

        bool on = browser.KeepHistoryForReview(true);
        navigated = await browser.NavigateAsync(new Uri($"https://{Host}/settings-on.html"));
        bool recorded = await WaitUntil(() => browser.SuggestForReview("Settings visit on").Count == 1);
        Record("settings-history-on-records", on && navigated && browser.HistoryKeptForReview && recorded && browser.HistoryCountForReview == before + 1,
            $"switched={on}; navigated={navigated}; recorded={recorded}; count {before} -> {browser.HistoryCountForReview}");

        bool cleared = browser.ClearHistoryForReview(root!);
        browser.SaveHistoryForReview();
        bool fileEmpty = !File.Exists(browser.HistoryPathForReview) || (await File.ReadAllTextAsync(browser.HistoryPathForReview)).Trim() is "[]" or "";
        Record("settings-history-clear", cleared && browser.HistoryCountForReview == 0 && fileEmpty && browser.HistoryClearedShownForReview && browser.SuggestForReview("Settings").Count == 0,
            $"via the confirmed action; cleared={cleared}; count={browser.HistoryCountForReview}; file empty={fileEmpty}; said in place={browser.HistoryClearedShownForReview}");
        context.Step("browser/settings history");

        // ── Cookies ──────────────────────────────────────────────────────────────
        navigated = await browser.NavigateAsync(new Uri($"https://{Host}/settings-cookie.html"));
        string set = navigated ? await browser.ExecuteScriptAsync("document.cookie = 'deckle=1; path=/'; document.cookie") : "";
        bool deleted = await browser.DeleteCookiesForReviewAsync(root!);
        string after = await browser.ExecuteScriptAsync("document.cookie");
        Record("settings-cookies-delete", navigated && set.Contains("deckle=1") && deleted && after == "\"\"" && browser.CookiesNoteForReview.Length > 0,
            $"via the confirmed action; cookie set={set.Contains("deckle=1")}; deleted={deleted}; cookie after is empty={after == "\"\""}; said in place={browser.CookiesNoteForReview.Length > 0}");
        context.Step("browser/settings cookies");

        // ── Tracking protection ──────────────────────────────────────────────────
        string? level = browser.TrackingLevelForReview;
        bool trackingOff = browser.TrackingProtectionForReview(false);
        string? offLevel = browser.TrackingLevelForReview;
        bool trackingOn = browser.TrackingProtectionForReview(true);
        string? onLevel = browser.TrackingLevelForReview;
        Record("settings-tracking-protection", level == "Strict" && trackingOff && offLevel == "Balanced" && trackingOn && onLevel == "Strict",
            $"at the start={level}; off -> {offLevel}; on -> {onLevel}");
        context.Step("browser/settings tracking");

        const string ClickScroll = "(function(){document.getElementById('b').click();return window.__after;})()";
        navigated = await browser.NavigateAsync(new Uri($"https://{Host}/settings-scroll.html"));
        string offAfter = navigated ? await browser.ExecuteScriptAsync(ClickScroll) : "";
        Record("settings-scroll-off-flattens-smooth-scrolling", navigated && offAfter == "2000", $"scrollY right after a smooth scrollTo to 2000, switch off: {offAfter}");

        bool smoothOn = await browser.SmoothScrollingForReviewAsync(true);
        bool flattened = browser.ScrollFlattenedForReview;
        navigated = await browser.NavigateAsync(new Uri($"https://{Host}/settings-scroll.html"));
        string onAfter = navigated ? await browser.ExecuteScriptAsync(ClickScroll) : "";
        bool onScrolledSmoothly = double.TryParse(onAfter, out double onY) && onY < 2000;
        Record("settings-scroll-on-lets-the-site-scroll-smoothly", smoothOn && navigated && (flattened ? onAfter == "2000" : onScrolledSmoothly),
            $"switch on={smoothOn}; Windows animations off={flattened}; scrollY right after: {onAfter}");
        bool smoothOff = await browser.SmoothScrollingForReviewAsync(false);
        Record("settings-scroll-switch-back-off", smoothOff && browser.ScrollFlattenedForReview, $"switched={smoothOff}; flattened={browser.ScrollFlattenedForReview}");
        context.Step("browser/settings scrolling");

        int raisedBefore = browser.ExternalLaunchesRaisedForReview;
        int askedBefore = browser.ExternalQuestionsAskedForReview;
        int openedBefore = browser.ExternalLaunchesOpenedForReview;
        navigated = await browser.NavigateAsync(new Uri($"https://{Host}/settings-external.html"));
        // The click comes from ExecuteScriptAsync, which counts as a person's click (TabsWalk.cs): a click
        // from the page's own timer carried only what was left of an earlier activation, which expires
        // after about 5 s, so on a loaded machine the engine cancelled the launch without a question.
        if (navigated) await browser.ExecuteScriptAsync("document.getElementById('m').click()");
        bool questionShown = navigated && await WaitUntil(() => browser.ExternalQuestionOnScreenForReview, 5000);
        int raised = browser.ExternalLaunchesRaisedForReview - raisedBefore;
        int externalAsked = browser.ExternalQuestionsAskedForReview - askedBefore;
        bool externalAnswered = questionShown && browser.CancelExternalQuestionForReview();
        bool externalClosed = externalAnswered && await WaitUntil(() => !browser.ExternalQuestionOnScreenForReview, 3000);
        await Task.Delay(300);
        int externalOpened = browser.ExternalLaunchesOpenedForReview - openedBefore;
        Record("settings-external-launch-from-a-page-asks", navigated && questionShown && raised == 1 && externalAsked == 1 && externalClosed && externalOpened == 0,
            $"navigated={navigated}; launches the engine raised={raised}; questions asked={externalAsked}; answered Cancel={externalAnswered}; question closed={externalClosed}; launched={externalOpened}");
        context.Step("browser/settings external");
        // ── Permissions: a tile per kind, taken back from the settings ───────────
        const string Origin = "https://browser.test";
        browser.ForgetPermissionForReview(Origin, PermissionKind.Geolocation);
        Task<Guid> asking = browser.OpenTabAsync(new Uri($"{Origin}/settings-geo.html"));
        bool asked = await browser.WaitForPermissionQuestionAsync(TimeSpan.FromSeconds(20));
        if (asked) browser.AnswerPermission(PermissionDecision.Block);
        Guid geoTab = await asking;
        bool answered = await WaitUntil(() => browser.StoredPermissionOf(Origin, PermissionKind.Geolocation) == PermissionDecision.Block);
        Record("settings-permission-given", asked && answered, $"asked={asked}; blocked and stored={answered}");

        bool flyoutOpened = browser.ClickSiteSettingsForReview();
        await Task.Delay(400);
        bool inFlyout = browser.SiteSettingsPermissionLinesForReview.Any(l => l.StartsWith("Location", StringComparison.Ordinal));
        browser.HideSiteSettingsForReview();
        Record("settings-permission-in-the-flyout-first", flyoutOpened && inFlyout, $"flyout opened={flyoutOpened}; lists the location={inFlyout}");

        bool reopened = browser.OpenSettingsForReview() && await WaitUntil(() => browser.SettingsShownForReview);
        await Task.Delay(600);
        IReadOnlyDictionary<PermissionKind, int> tiles = browser.PermissionTilesForReview;
        bool tile = tiles.TryGetValue(PermissionKind.Geolocation, out int sites) && sites >= 1;
        bool site = browser.PermissionSiteShownForReview(PermissionKind.Geolocation, "browser.test");
        Record("settings-permission-tile-lists-the-site", reopened && tile && site && !browser.PermissionsEmptyShownForReview,
            $"settings shown={reopened}; tiles={tiles.Count}; location tile sites={sites}; site listed={site}");

        bool took = browser.RemovePermissionForReview(PermissionKind.Geolocation, "browser.test");
        bool gone = browser.StoredPermissionOf(Origin, PermissionKind.Geolocation) is null
            && !browser.PermissionSiteShownForReview(PermissionKind.Geolocation, "browser.test");
        Record("settings-permission-remove", took && gone && browser.PermissionTilesForReview.ContainsKey(PermissionKind.Geolocation) == false
            && browser.PermissionsEmptyShownForReview == (browser.PermissionTilesForReview.Count == 0),
            $"pressed={took}; answer gone and row gone={gone}; tiles left={browser.PermissionTilesForReview.Count}; empty line shown={browser.PermissionsEmptyShownForReview}");

        await browser.SelectAsync(geoTab);
        await Task.Delay(300);
        bool flyoutAgain = browser.ClickSiteSettingsForReview();
        await Task.Delay(400);
        bool stillListed = browser.SiteSettingsPermissionLinesForReview.Any(l => l.StartsWith("Location", StringComparison.Ordinal));
        browser.HideSiteSettingsForReview();
        Record("settings-permission-gone-from-the-flyout", flyoutAgain && !stillListed, $"flyout opened={flyoutAgain}; still lists the location={stillListed}");
        browser.CloseTab(geoTab);
        context.Step("browser/settings permissions");

        // ── Shortcuts: listed, grouped, read-only ────────────────────────────────
        bool again = browser.OpenSettingsForReview() && await WaitUntil(() => browser.SettingsShownForReview);
        await Task.Delay(400);
        var shortcuts = browser.ShortcutsShownForReview;
        bool hasAddress = shortcuts.Any(r => r.Group == "Window" && r.Action == "Go to the address field" && r.Chords.Contains("Ctrl+K"));
        bool hasQuit = shortcuts.Any(r => r.Group == "Window" && r.Action == "Quit" && r.Chords.Contains("Ctrl+Shift+Q"));
        bool named = shortcuts.Count > 0 && shortcuts.All(r => r.Action.Length > 0 && !r.Action.StartsWith("Shortcut_", StringComparison.Ordinal) && r.Group.Length > 0 && !r.Group.StartsWith("ShortcutGroup_", StringComparison.Ordinal));
        bool grouped = shortcuts.Select(r => r.Group).Distinct().SequenceEqual(["Tabs and sites", "Page", "Window"]);
        Record("settings-shortcuts-listed", again && hasAddress && hasQuit && named && grouped,
            $"rows={shortcuts.Count}; Ctrl+K listed={hasAddress}; Ctrl+Shift+Q listed={hasQuit}; named={named}; groups in order={grouped}");
        context.Step("browser/settings shortcuts");

        string startMenu = Path.Combine(folder, "settings-start-menu");
        if (Directory.Exists(startMenu)) Directory.Delete(startMenu, true);
        var appAddress = new Uri($"https://{Host}/settings-app.html");
        string iconFile = Path.Combine(AppPaths.GetModuleDirectory("browser"), "Apps", WebApps.Key(appAddress) + ".ico");
        var opened = new List<Uri>();
        var closed = new List<Uri>();
        Action<Uri>? previousOpen = BrowserWindow.OpenApp;
        Action<Uri>? previousClose = BrowserWindow.CloseApp;
        BrowserWindow.ProgramsFolderForReview = startMenu;
        BrowserWindow.OpenApp = opened.Add;
        BrowserWindow.CloseApp = closed.Add;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(iconFile)!);
            byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
            await File.WriteAllBytesAsync(iconFile, WebApps.IcoFromPng(png)!);

            await browser.SelectAsync(tab);
            await Task.Delay(300);
            bool noneYet = browser.OpenSettingsForReview() && await WaitUntil(() => browser.SettingsShownForReview);
            await Task.Delay(400);
            Record("settings-apps-empty-line", noneYet && browser.AppTilesForReview.Count == 0 && browser.AppsEmptyShownForReview,
                $"settings shown={noneYet}; tiles={browser.AppTilesForReview.Count}; empty line shown={browser.AppsEmptyShownForReview}");

            string lnk = BrowserWindow.InstallAppForReview(appAddress, "Settings app", startMenu);
            await browser.SelectAsync(tab);
            await Task.Delay(300);
            bool shownAgain = browser.OpenSettingsForReview() && await WaitUntil(() => browser.SettingsShownForReview);
            await Task.Delay(600);
            var tilesShown = browser.AppTilesForReview;
            bool listed = tilesShown.Count == 1 && tilesShown[0].Name == "Settings app" && tilesShown[0].Domain == Host && tilesShown[0].HasIcon;
            Record("settings-apps-tile-reads-the-entry", shownAgain && listed && !browser.AppsEmptyShownForReview,
                $"settings shown={shownAgain}; tiles={tilesShown.Count}; name={tilesShown.FirstOrDefault().Name}; domain={tilesShown.FirstOrDefault().Domain}; icon={tilesShown.FirstOrDefault().HasIcon}");

            byte[] linkBytes = await File.ReadAllBytesAsync(lnk);
            bool refusedEmpty = !browser.RenameAppForReview("Settings app", "   ") && browser.AppNameErrorForReview("Settings app").Length > 0 && File.Exists(lnk);
            bool refusedReserved = !browser.RenameAppForReview("Settings app", "con") && browser.AppNameErrorForReview("Settings app").Length > 0 && File.Exists(lnk);
            Record("settings-apps-rename-refuses-an-empty-or-reserved-name", refusedEmpty && refusedReserved, $"empty refused={refusedEmpty}; reserved refused={refusedReserved}");

            bool renamed = browser.RenameAppForReview("Settings app", "Renamed app");
            string renamedLnk = Path.Combine(startMenu, "Renamed app.lnk");
            bool sameLink = File.Exists(renamedLnk) && (await File.ReadAllBytesAsync(renamedLnk)).AsSpan().SequenceEqual(linkBytes);
            Record("settings-apps-rename-renames-the-entry", renamed && !File.Exists(lnk) && sameLink && browser.AppTilesForReview.Select(t => t.Name).SequenceEqual(["Renamed app"])
                && browser.AppNameErrorForReview("Renamed app").Length == 0,
                $"renamed={renamed}; old gone={!File.Exists(lnk)}; new exists={File.Exists(renamedLnk)}; same link and identity={sameLink}; tiles={string.Join(",", browser.AppTilesForReview.Select(t => t.Name))}");

            bool pressedOpen = browser.OpenAppForReview("Renamed app");
            Record("settings-apps-open", pressedOpen && opened.SequenceEqual([appAddress]), $"pressed={pressedOpen}; opened={opened.Count}");

            bool removedApp = browser.RemoveAppForReview("Renamed app");
            Record("settings-apps-remove", removedApp && !File.Exists(renamedLnk) && !File.Exists(iconFile) && closed.SequenceEqual([appAddress])
                && browser.AppTilesForReview.Count == 0 && browser.AppsEmptyShownForReview,
                $"via the confirmed action; removed={removedApp}; entry gone={!File.Exists(renamedLnk)}; icon gone={!File.Exists(iconFile)}; window closed asked={closed.Count}; tiles={browser.AppTilesForReview.Count}; empty line shown={browser.AppsEmptyShownForReview}");
        }
        finally
        {
            BrowserWindow.ProgramsFolderForReview = null;
            BrowserWindow.OpenApp = previousOpen;
            BrowserWindow.CloseApp = previousClose;
        }
        context.Step("browser/settings apps");

        // ── Leave by selecting the tab ───────────────────────────────────────────
        await browser.SelectAsync(tab);
        await Task.Delay(300);
        Record("settings-leave-by-selecting-a-tab", !browser.SettingsShownForReview && !browser.PageHostHiddenForReview && !browser.SettingsButtonSelectedForReview,
            $"shown={browser.SettingsShownForReview}; page host hidden={browser.PageHostHiddenForReview}; button selected={browser.SettingsButtonSelectedForReview}");

        if (failures.Count > 0) throw new InvalidOperationException("settings walk: " + string.Join(" | ", failures));
    }
}
