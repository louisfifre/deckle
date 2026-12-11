using Deckle.Browser.Views;
using Deckle.Core;
using Deckle.Hosting.SelfCheck;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

internal static class SecurityWalk
{
    private const string Host = "browser.test";
    private const string Origin = "https://browser.test";

    private const string GeolocationPage =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>asking</title></head>"
        + "<body style=\"margin:0;background:#34495e;color:#fff;font-family:Segoe UI,sans-serif\">"
        + "<h1 style=\"padding:48px\">This page asks for the location</h1>"
        + "<script>navigator.geolocation.getCurrentPosition("
        + "function () { document.title = 'allowed'; },"
        + "function (e) { document.title = 'denied:' + e.code; });</script></body></html>";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser, bool capturePermission, bool captureDownloads, bool loaded)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        string pages = Path.Combine(context.OutputFolder, "pages");
        var failures = new List<string>();
        Task Note(string line) => File.AppendAllTextAsync(measures, line + Environment.NewLine);

        Directory.CreateDirectory(pages);
        await File.WriteAllTextAsync(Path.Combine(pages, "geo.html"), GeolocationPage);
        browser.MapVirtualHost(Host, pages);

        Guid mainTab = browser.Session.SelectedId ?? Guid.Empty;

        await Note($"strict tracking prevention in force (read back): {(browser.StrictTrackingApplied ? "yes" : "NO")}");
        if (!browser.StrictTrackingApplied) failures.Add("strict tracking prevention was not in force");
        await Note($"web engine version: {browser.EngineVersion}");

        Task<Guid> opening = browser.OpenTabAsync(new Uri($"{Origin}/geo.html"));
        bool asked = await browser.WaitForPermissionQuestionAsync(TimeSpan.FromSeconds(20));
        await Note($"a page asking for the location makes the question appear: {(asked ? "pass" : "FAIL")}");
        if (asked)
        {
            await Task.Delay(700);
            if (capturePermission)
            {
                context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                    context.Run, browser, "browser", "permission", "A site asks for the location", loaded, 0));
            }
            browser.AnswerPermission(PermissionDecision.Block);
        }
        else
        {
            failures.Add("no permission question appeared");
        }

        Guid tab = await opening;
        await Task.Delay(1000);
        string title = await browser.ExecuteScriptAsync("document.title");
        bool refused = title == "\"denied:1\"";
        PermissionDecision? stored = browser.StoredPermissionOf(Origin, PermissionKind.Geolocation);
        bool kept = stored == PermissionDecision.Block;
        await Note($"Block: the page saw the refusal {(refused ? "pass" : "FAIL")}, the answer is stored {(kept ? "pass" : "FAIL")}");
        if (asked && !refused) failures.Add($"after Block the page's title read {title}");
        if (asked && !kept) failures.Add($"the stored answer is {stored?.ToString() ?? "none"}, Block expected");
        context.Step("browser/permission done");

        Task<Guid> plain = browser.OpenTabAsync(new Uri($"http://{Host}/geo.html"));
        await plain;
        await Task.Delay(2000);
        string protocol = await browser.ExecuteScriptAsync("location.protocol");
        bool upgraded = protocol == "\"https:\"";
        await Note($"an http address is moved to https: {(upgraded ? "pass" : "FAIL")}");
        if (!upgraded) failures.Add($"after an http address the page's protocol read {protocol}");
        context.Step("browser/https-first done");

        {
            Guid[] ids = [mainTab, await plain];
            var read = ids.Select(browser.WebViewSettingsForReview).Where(s => s is not null).Select(s => s!).ToList();
            void Data(string name, Func<BrowserWindow.ReviewWebViewSettings, bool> off) =>
                WalkChecks.Write(context.OutputFolder, name, read.Count == ids.Length && read.All(off),
                    $"views={read.Count} of {ids.Length}; off={read.Count(off)}");
            Data("d7.9-web-messages-off", s => !s.WebMessageEnabled);
            Data("d7.9-host-objects-off", s => !s.HostObjectsAllowed);
            Data("d7.9-devtools-off", s => !s.DevToolsEnabled);
            Data("d7.9-autofill-off", s => !s.AutofillEnabled);
            Data("d7.9-password-saving-off", s => !s.PasswordSaveEnabled);
            string root = Path.GetFullPath(AppPaths.UserDataRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            bool own = read.Count == ids.Length
                && read.All(s => (Path.GetFullPath(s.UserDataFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar)
                    .StartsWith(root, StringComparison.OrdinalIgnoreCase));
            WalkChecks.Write(context.OutputFolder, "d7.9-data-folder-own", own, own ? "true" : "false");
        }

        browser.CloseTab(tab);
        await Task.Delay(500);
        browser.ShowDownloads();
        await Task.Delay(800);
        if (captureDownloads)
        {
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", "downloads", "The downloads flyout, empty", loaded, 0));
        }
        browser.HideDownloads();
        context.Step("browser/downloads done");

        var priv = new BrowserWindow(true);
        OffscreenWindow.ShowInactive(priv);
        bool privLoaded = await WaitUntilLoadedAsync(priv);
        await priv.NavigateAsync(new Uri(Path.Combine(pages, "geo.html")));
        bool isPrivate = priv.IsPrivate && priv.WebViewIsPrivate == true && browser.WebViewIsPrivate == false;
        await Note($"a private window runs its web view in private mode (the main window's does not): {(isPrivate ? "pass" : "FAIL")} (loaded={privLoaded})");
        if (!isPrivate) failures.Add("the private window's web view is not in private mode");
        priv.Close();
        context.Step("browser/private done");

        if (failures.Count > 0) throw new InvalidOperationException(string.Join("; ", failures));
    }
}
