using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Deckle.Browser.Views;
using Deckle.Hosting.SelfCheck;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.App;

// The walk of the gates D7.1, D7.5 and D7.10 of the quality rubric: what the
// unit tests of their clauses cannot say, read in the window itself. Each clause
// is one line of checks.jsonl (WalkChecks); a clause the product fails is written
// as a check that does not hold, never left out. Pages are local: the virtual
// hosts of this walk map to its own folder, and the one plain http page comes from
// a listener on the loopback address (HTTPS-first leaves loopback alone).
//
//   D7.1   the address field when it has no focus: it shows the registrable domain
//          and nothing else; when the domain does not fit it is cut on the left (the
//          end shown); a plain http page says "Not secure" in words.
//   D7.5   the five kinds a page can ask for are refused until the user says yes; a
//          page in a hidden tab does not make the prompt appear; the prompt names
//          the registrable domain; the site settings list each grant and remove it.
//   D7.10  the engine's version was read at the window's start; an engine out of
//          date is said where Deckle says problems (the notice bar above the page).
//
// Details hold counts, sizes, element names and the five kinds' names: never an
// address, a host or a title. Nothing is pressed with a real key or pointer: the
// dialog and the settings are pressed through their own UI Automation peers.
internal static class Gates2Walk
{
    public const string Slug = "gates2";

    private const string FieldHost = "www.gates-field.test";
    private const string FieldDomain = "gates-field.test";
    // 60 letters and hyphens in one label: far wider than the panel's field.
    private const string LongLabel = "a-registrable-domain-far-too-long-for-the-address-field-xyz";
    private const string PermHost = "sub.gates-perm.test";
    private const string PermDomain = "gates-perm.test";
    private const string PermOrigin = "https://sub.gates-perm.test";

    private static readonly (PermissionKind Kind, string Name, string File, string Script)[] Kinds =
    [
        (PermissionKind.Camera, "camera", "perm-camera.html",
            "navigator.mediaDevices.getUserMedia({video:true}).then(function(s){document.title='granted';s.getTracks().forEach(function(t){t.stop();});},function(e){document.title='denied:'+e.name;});"),
        (PermissionKind.Microphone, "microphone", "perm-microphone.html",
            "navigator.mediaDevices.getUserMedia({audio:true}).then(function(s){document.title='granted';s.getTracks().forEach(function(t){t.stop();});},function(e){document.title='denied:'+e.name;});"),
        (PermissionKind.Geolocation, "position", "perm-position.html",
            "navigator.geolocation.getCurrentPosition(function(){document.title='granted';},function(e){document.title='denied:'+e.code;});"),
        (PermissionKind.Notifications, "notifications", "perm-notifications.html",
            "Notification.requestPermission().then(function(p){document.title=p==='granted'?'granted':'denied:'+p;});"),
        (PermissionKind.ClipboardRead, "clipboard", "perm-clipboard.html",
            "navigator.clipboard.readText().then(function(){document.title='granted';},function(e){document.title='denied:'+e.name;});"),
    ];

    private static string Page(string title, string script) =>
        $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title></head>"
        + "<body style=\"margin:0;background:#34495e;color:#fff;font-family:Segoe UI,sans-serif\"><h1 style=\"padding:48px\">Gates</h1>"
        + (script.Length > 0 ? $"<script>{script}</script>" : "") + "</body></html>";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string folder = context.OutputFolder;
        string pages = Path.Combine(folder, "gates2-pages");
        Directory.CreateDirectory(pages);
        await File.WriteAllTextAsync(Path.Combine(pages, "p.html"), Page("Gates page", ""));
        foreach ((PermissionKind kind, _, string file, string script) in Kinds)
        {
            // The clipboard needs a focused document: its page asks when the walk says so (window.ask), once the focus is emulated.
            string body = kind == PermissionKind.ClipboardRead ? $"window.ask=function(){{{script}}};" : script;
            await File.WriteAllTextAsync(Path.Combine(pages, file), Page("pending", body));
        }
        // Asks for the location a second after it loaded, and says it did (window.__asked).
        await File.WriteAllTextAsync(Path.Combine(pages, "perm-later.html"), Page("pending",
            "setTimeout(function(){window.__asked=true;navigator.geolocation.getCurrentPosition(function(){document.title='granted';},function(e){document.title='denied:'+e.code;});},1200);"));
        browser.MapVirtualHost(FieldHost, pages);
        browser.MapVirtualHost(LongLabel + ".test", pages);
        browser.MapVirtualHost(PermHost, pages);
        browser.SetPaneOpen(true);
        await Task.Delay(400);

        Guid home = browser.Session.SelectedId ?? Guid.Empty;
        var written = new HashSet<string>();
        void Check(string name, bool holds, string detail)
        {
            written.Add(name);
            WalkChecks.Write(folder, name, holds, detail);
        }

        // A section: a failure of the walk itself leaves its remaining checks failing, with the exception's type only.
        async Task Section(string[] names, Func<Task> body)
        {
            try { await body(); }
            catch (Exception ex)
            {
                foreach (string name in names.Where(n => !written.Contains(n)))
                    Check(name, false, $"the walk could not read it: {ex.GetType().Name}");
            }
        }

        var clock = Stopwatch.StartNew();
        await Section(["d7.1-field-shows-registrable-domain", "d7.1-cuts-from-left", "d7.1-not-secure-in-words"], () => FieldAsync(browser, home, Check));
        await Section(["d7.5-refused-until-yes", "d7.5-prompt-names-domain"], () => RefusedAsync(browser, home, Check));
        await Section(["d7.5-only-viewed-tab-asks"], () => HiddenTabAsync(browser, home, Check));
        await Section(["d7.5-settings-list-grants", "d7.5-settings-remove-grant"], () => SettingsAsync(browser, home, Check));
        await Section(["d7.10-version-read-at-launch", "d7.10-out-of-date-shown"], () => EngineAsync(browser, Check));
        await File.AppendAllTextAsync(Path.Combine(folder, "measures.txt"),
            string.Create(CultureInfo.InvariantCulture, $"gates2 walk: {clock.Elapsed.TotalSeconds:0.0} s{Environment.NewLine}"));

        if (home != Guid.Empty) await browser.SelectAsync(home);
        // Run alone, the target has to show a view of what it walked.
        if (context.TargetView == Slug)
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(context.Run, browser, "browser", Slug, "The window after the gates walk", true, 0));
        context.Step("browser/gates2 done");
    }

    // ── D7.1 ─────────────────────────────────────────────────────────────────

    private static async Task FieldAsync(BrowserWindow browser, Guid home, Action<string, bool, string> check)
    {
        // The field has no focus: the shown page's name, not the typed address, is what is asked.
        if (browser.ContentRoot.FindName("PaneToggleButton") is Control away) away.Focus(FocusState.Programmatic);
        await Task.Delay(300);

        var cases = new List<(Uri Uri, string Expected)>
        {
            (new Uri($"https://{FieldHost}/p.html?q=1#part"), FieldDomain),
            (new Uri($"https://{FieldDomain}/p.html"), FieldDomain),
            (new Uri($"https://{LongLabel}.test/p.html"), LongLabel + ".test"),
        };
        int matching = 0;
        bool unfocused = !browser.AddressHasFocusForReview;
        Guid longTab = Guid.Empty;
        Guid firstTab = Guid.Empty;
        foreach ((Uri uri, string expected) in cases)
        {
            Guid id = await browser.OpenTabAsync(uri);
            if (firstTab == Guid.Empty) firstTab = id;
            if (uri.Host.StartsWith(LongLabel, StringComparison.Ordinal)) longTab = id;
            await Until(() => browser.AddressTextForReview == expected, 3000);
            unfocused &= !browser.AddressHasFocusForReview;
            if (browser.AddressTextForReview == expected) matching++;
        }
        // Always: going back to a tab shows its name again.
        await browser.SelectAsync(firstTab);
        await Until(() => browser.AddressTextForReview == FieldDomain, 3000);
        bool again = browser.AddressTextForReview == FieldDomain;
        check("d7.1-field-shows-registrable-domain", matching == cases.Count && again && unfocused,
            $"pages={cases.Count} matching={matching} afterSelectingBack={again} unfocused={unfocused}");

        // The long domain: where does the field's own scroller stand?
        await browser.SelectAsync(longTab);
        await Until(() => browser.AddressTextForReview == LongLabel + ".test", 3000);
        await Task.Delay(700);
        AutoSuggestBox? box = Descendants<AutoSuggestBox>(browser.ContentRoot).FirstOrDefault(b => b.Name == "AddressBox");
        TextBox? inner = box is null ? null : Descendants<TextBox>(box).FirstOrDefault();
        ScrollViewer? scroller = inner is null ? null : Descendants<ScrollViewer>(inner).FirstOrDefault(s => s.Name == "ContentElement") ?? Descendants<ScrollViewer>(inner).FirstOrDefault();
        if (scroller is null)
        {
            check("d7.1-cuts-from-left", false, "scroller=False: the field's text has no scroller to read");
        }
        else
        {
            // How it is decided: the text does not fit when the scroller's extent is wider than its viewport; the cut is on the left
            // when the scroller rests at its far end (the end of the text shown), on the right when it rests at its start.
            double extent = scroller.ExtentWidth, viewport = scroller.ViewportWidth, offset = scroller.HorizontalOffset, scrollable = scroller.ScrollableWidth;
            bool fits = scrollable < 1;
            bool endShown = !fits && offset >= scrollable - 1;
            bool startShown = offset < 1;
            string rtl = inner!.FlowDirection.ToString();
            check("d7.1-cuts-from-left", !fits && endShown && !startShown,
                string.Create(CultureInfo.InvariantCulture,
                    $"fits={fits} endShown={endShown} startShown={startShown} extent={extent:0} viewport={viewport:0} offset={offset:0} scrollable={scrollable:0} textLength={inner.Text.Length} flowDirection={rtl}"));
        }

        // A page over plain http: the words are in the field.
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var cancel = new CancellationTokenSource();
        Task serving = ServeAsync(listener, cancel.Token);
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Guid http = await browser.OpenTabAsync(new Uri($"http://127.0.0.1:{port}/"));
            await Until(() => browser.AddressTextForReview.Contains("Not secure", StringComparison.OrdinalIgnoreCase), 3000);
            string text = browser.AddressTextForReview;
            bool words = text.Contains("Not secure", StringComparison.OrdinalIgnoreCase);
            bool domain = text.Contains("127.0.0.1", StringComparison.Ordinal);
            check("d7.1-not-secure-in-words", words && domain, $"words={words} domainShown={domain} fieldLength={text.Length}");
            browser.CloseTab(http);
        }
        finally
        {
            await cancel.CancelAsync();
            listener.Stop();
            try { await serving; } catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException) { }
        }

        // Every tab this section opened is closed.
        foreach (Guid id in browser.TabOrderForReview.Where(t => t != home).ToList()) browser.CloseTab(id);
        if (home != Guid.Empty) await browser.SelectAsync(home);
    }

    private static async Task ServeAsync(TcpListener listener, CancellationToken token)
    {
        byte[] body = Encoding.UTF8.GetBytes("<!doctype html><html><head><meta charset=\"utf-8\"><title>Plain</title><link rel=\"icon\" href=\"data:,\"></head><body>Plain http</body></html>");
        byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        while (!token.IsCancellationRequested)
        {
            using TcpClient client = await listener.AcceptTcpClientAsync(token);
            try
            {
                NetworkStream stream = client.GetStream();
                var buffer = new byte[4096];
                _ = await stream.ReadAsync(buffer, token);
                await stream.WriteAsync(head, token);
                await stream.WriteAsync(body, token);
            }
            catch (Exception ex) when (ex is IOException or SocketException) { }
        }
    }

    // ── D7.5 ─────────────────────────────────────────────────────────────────

    private static async Task RefusedAsync(BrowserWindow browser, Guid home, Action<string, bool, string> check)
    {
        int asked = 0, grantedBefore = 0, deniedAfter = 0, storedAllow = 0;
        var notAsked = new List<string>();
        var states = new List<string>();
        var grantedWithout = new List<string>();
        bool promptChecked = false, namesRegistrable = false, showsHost = false;
        string promptDetail = "asked=False";

        foreach ((PermissionKind kind, string name, string file, _) in Kinds)
        {
            browser.ForgetPermissionForReview(PermOrigin, kind);
            Task<Guid> opening = browser.OpenTabAsync(new Uri($"{PermOrigin}/{file}"));
            if (kind == PermissionKind.ClipboardRead)
            {
                await opening;
                await browser.CallDevToolsForReviewAsync("Emulation.setFocusEmulationEnabled", "{\"enabled\":true}");
                await browser.ExecuteScriptAsync("window.ask();0");
            }
            bool question = await browser.WaitForPermissionQuestionAsync(TimeSpan.FromSeconds(6));
            if (question)
            {
                asked++;
                await Task.Delay(400);
                // Before any answer: the page's request is pending, never granted; nothing is stored.
                bool granted = browser.ShownTitleForReview.StartsWith("granted", StringComparison.Ordinal);
                if (granted) { grantedBefore++; grantedWithout.Add(name); }
                if (browser.StoredPermissionOf(PermOrigin, kind) == PermissionDecision.Allow) storedAllow++;
                if (!promptChecked)
                {
                    // The first prompt shown is read once, for the clause about its words.
                    string[] texts = OpenPopupTexts(browser);
                    namesRegistrable = texts.Any(t => t.Contains(PermDomain, StringComparison.OrdinalIgnoreCase));
                    showsHost = texts.Any(t => t.Contains(PermHost, StringComparison.OrdinalIgnoreCase));
                    promptChecked = true;
                    promptDetail = $"asked=True matches={namesRegistrable} showsSubdomain={showsHost} texts={texts.Length} kind={name}";
                }
                if (!browser.ClickPermissionButtonForReview(allow: false)) throw new InvalidOperationException("the dialog's Block button offered no invoke");
                await Until(() => browser.StoredPermissionOf(PermOrigin, kind) == PermissionDecision.Block, 8000);
            }
            else
            {
                notAsked.Add(name);
            }
            Guid tab = await opening;
            await Until(() => browser.ShownTitleForReview.StartsWith("denied", StringComparison.Ordinal), 4000);
            string title = browser.ShownTitleForReview;
            if (title.StartsWith("granted", StringComparison.Ordinal)) { grantedBefore++; grantedWithout.Add(name); }
            if (question && title.StartsWith("denied", StringComparison.Ordinal)) deniedAfter++;
            states.Add($"{name}:{(title.StartsWith("denied", StringComparison.Ordinal) ? "denied" : title.StartsWith("granted", StringComparison.Ordinal) ? "granted" : title == "pending" ? "pending" : "other")}");
            browser.ForgetPermissionForReview(PermOrigin, kind);
            browser.CloseTab(tab);
            await Task.Delay(200);
        }

        check("d7.5-refused-until-yes", grantedBefore == 0 && storedAllow == 0 && deniedAfter == asked,
            $"kinds={Kinds.Length} asked={asked} grantedWithoutAnswer={grantedBefore} allowStoredWithoutAnswer={storedAllow} deniedAfterBlock={deniedAfter} notAsked=[{string.Join(",", notAsked)}] finalStates=[{string.Join(",", states)}] granted=[{string.Join(",", grantedWithout)}]");
        check("d7.5-prompt-names-domain", promptChecked && namesRegistrable && !showsHost, promptDetail);
        if (home != Guid.Empty) await browser.SelectAsync(home);
    }

    // A page in a tab that is not shown asks: the prompt must not appear while it is hidden.
    private static async Task HiddenTabAsync(BrowserWindow browser, Guid home, Action<string, bool, string> check)
    {
        browser.ForgetPermissionForReview(PermOrigin, PermissionKind.Geolocation);
        Guid viewed = browser.Session.SelectedId ?? home;
        Guid hidden = await browser.OpenTabAsync(new Uri($"{PermOrigin}/perm-later.html"));
        // Straight away: the page asks 1.2 s after its script began; the tab is hidden by then.
        await browser.SelectAsync(viewed);
        bool shownTabIsViewed = browser.Session.SelectedId == viewed;
        bool askedWhileHidden = await browser.WaitForPermissionQuestionAsync(TimeSpan.FromSeconds(4));
        if (askedWhileHidden) browser.ClickPermissionButtonForReview(allow: false);
        await Task.Delay(300);

        await browser.SelectAsync(hidden);
        string asked = (await browser.ExecuteScriptAsync("window.__asked===true")).Trim();
        bool pageAsked = asked == "true";
        bool onShow = !askedWhileHidden && await browser.WaitForPermissionQuestionAsync(TimeSpan.FromSeconds(3));
        if (onShow) browser.ClickPermissionButtonForReview(allow: false);
        await Task.Delay(300);
        browser.ForgetPermissionForReview(PermOrigin, PermissionKind.Geolocation);
        browser.CloseTab(hidden);
        if (home != Guid.Empty) await browser.SelectAsync(home);

        // Decided only when the page did ask while hidden: otherwise the walk did not exercise the clause.
        check("d7.5-only-viewed-tab-asks", shownTabIsViewed && pageAsked && !askedWhileHidden,
            $"otherTabShown={shownTabIsViewed} pageAskedBeforeShown={pageAsked} promptWhileHidden={askedWhileHidden} promptWhenShown={onShow}");
    }

    private static async Task SettingsAsync(BrowserWindow browser, Guid home, Action<string, bool, string> check)
    {
        browser.ForgetPermissionForReview(PermOrigin, PermissionKind.Notifications);
        browser.ForgetPermissionForReview(PermOrigin, PermissionKind.Geolocation);

        // One grant answered Allow (notifications: the page only learns it may ask), one answered Block.
        Task<Guid> opening = browser.OpenTabAsync(new Uri($"{PermOrigin}/perm-notifications.html"));
        bool first = await browser.WaitForPermissionQuestionAsync(TimeSpan.FromSeconds(8));
        bool allowClicked = first && browser.ClickPermissionButtonForReview(allow: true);
        Guid tab = await opening;
        await Until(() => browser.StoredPermissionOf(PermOrigin, PermissionKind.Notifications) == PermissionDecision.Allow, 5000);

        Task<bool> navigating = browser.NavigateAsync(new Uri($"{PermOrigin}/perm-position.html"));
        bool second = await browser.WaitForPermissionQuestionAsync(TimeSpan.FromSeconds(8));
        if (second) browser.ClickPermissionButtonForReview(allow: false);
        await Until(() => browser.StoredPermissionOf(PermOrigin, PermissionKind.Geolocation) == PermissionDecision.Block, 5000);
        await navigating;

        int stored = (browser.StoredPermissionOf(PermOrigin, PermissionKind.Notifications) is null ? 0 : 1)
            + (browser.StoredPermissionOf(PermOrigin, PermissionKind.Geolocation) is null ? 0 : 1);

        bool opened = browser.ClickSiteSettingsForReview();
        await Until(() => browser.SiteSettingsFlyoutOpenForReview, 3000);
        await Task.Delay(500);
        List<Button> removes = RemoveButtons(browser);
        string[] rows = OpenPopupTexts(browser);
        bool allowedShown = rows.Any(t => t.Contains("Allowed", StringComparison.Ordinal));
        bool blockedShown = rows.Any(t => t.Contains("Blocked", StringComparison.Ordinal));
        check("d7.5-settings-list-grants", opened && stored == 2 && removes.Count == stored && allowedShown && blockedShown,
            $"exists={opened} firstAsked={first} allowClicked={allowClicked} secondAsked={second} stored={stored} listed={removes.Count} allowedShown={allowedShown} blockedShown={blockedShown}");

        // Remove the notifications grant through its own button: only it goes.
        Button? target = removes.FirstOrDefault(b => b.Tag is Deckle.Browser.StoredPermission { Kind: PermissionKind.Notifications });
        bool invoked = target is not null && Invoke(target);
        await Until(() => browser.StoredPermissionOf(PermOrigin, PermissionKind.Notifications) is null, 3000);
        await Task.Delay(400);
        bool gone = browser.StoredPermissionOf(PermOrigin, PermissionKind.Notifications) is null;
        bool otherKept = browser.StoredPermissionOf(PermOrigin, PermissionKind.Geolocation) == PermissionDecision.Block;
        int listedAfter = RemoveButtons(browser).Count;
        check("d7.5-settings-remove-grant", opened && invoked && gone && otherKept && listedAfter == stored - 1,
            $"exists={opened} invoked={invoked} removedGone={gone} otherKept={otherKept} listedAfter={listedAfter}");

        browser.HideSiteSettingsForReview();
        browser.ForgetPermissionForReview(PermOrigin, PermissionKind.Geolocation);
        browser.CloseTab(tab);
        if (home != Guid.Empty) await browser.SelectAsync(home);
    }

    // The Remove buttons of the open site settings: each carries the grant it removes.
    private static List<Button> RemoveButtons(BrowserWindow browser) =>
        [.. OpenPopups(browser).SelectMany(p => Descendants<Button>(p.Child)).Where(b => b.Tag is Deckle.Browser.StoredPermission)];

    private static IEnumerable<Popup> OpenPopups(BrowserWindow browser) =>
        browser.ContentRoot.XamlRoot is { } root ? VisualTreeHelper.GetOpenPopupsForXamlRoot(root) : [];

    private static string[] OpenPopupTexts(BrowserWindow browser) =>
        [.. OpenPopups(browser).SelectMany(p => Descendants<TextBlock>(p.Child)).Select(t => t.Text).Where(t => t.Length > 0)];

    private static bool Invoke(Button button) =>
        FrameworkElementAutomationPeer.CreatePeerForElement(button)?.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke && TryInvoke(invoke);

    private static bool TryInvoke(IInvokeProvider invoke)
    {
        invoke.Invoke();
        return true;
    }

    // ── D7.10 ────────────────────────────────────────────────────────────────

    private static Task EngineAsync(BrowserWindow browser, Action<string, bool, string> check)
    {
        // Read at the window's start: the version is in the window before this walk began, and parses.
        string version = browser.EngineVersion;
        int? major = WebEngine.Major(version);
        check("d7.10-version-read-at-launch", version.Length > 0 && major is not null,
            $"source=window read={version.Length > 0} major={(major is { } m ? m.ToString(CultureInfo.InvariantCulture) : "none")}");

        // Where Deckle says problems: the notice bar above the page (and the engine bar at the top). The window decides
        // out of date at its first environment, privately; no existing seam or read-only member feeds it an older version,
        // so the "older than the minimum shows a notice" half cannot be walked without a change of the product.
        InfoBar? bar = Descendants<InfoBar>(browser.ContentRoot).FirstOrDefault(b => b.Name == "EngineBar");
        bool barOpen = bar is { IsOpen: true, Visibility: Visibility.Visible };
        bool consistent = barOpen == WebEngine.IsOutOfDate(version);
        check("d7.10-out-of-date-shown", false,
            $"seam=False barExists={bar is not null} barOpen={barOpen} consistentWithInstalledEngine={consistent} minimum={WebEngine.MinimumMajor}");
        return Task.CompletedTask;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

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

    private static IEnumerable<T> Descendants<T>(DependencyObject? parent) where T : DependencyObject
    {
        if (parent is null) yield break;
        if (parent is T self) yield return self;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            foreach (T found in Descendants<T>(VisualTreeHelper.GetChild(parent, i))) yield return found;
    }
}
