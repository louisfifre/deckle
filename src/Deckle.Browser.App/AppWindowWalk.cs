using System.Diagnostics;
using Deckle.Browser.Views;
using Deckle.Hosting.SelfCheck;

namespace Deckle.Browser.App;

internal static class AppWindowWalk
{
    public const string Slug = "app";

    private static readonly TimeSpan HiddenFor = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan BrowserClosedFor = TimeSpan.FromSeconds(2);

    private const int AwakeAnswerMs = 1000;

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser, Uri page, bool loaded)
    {
        string folder = context.OutputFolder;
        var failures = new List<string>();

        void Check(string name, bool holds, string detail)
        {
            WalkChecks.Write(folder, name, holds, detail);
            if (!holds) failures.Add($"{name}: {detail}");
        }

        async Task CheckStripAsync(string name, string head, string bodyAttributes, string strip, string buttons)
        {
            string file = Path.Combine(folder, $"strip-{name}.html");
            await File.WriteAllTextAsync(file, $"<!doctype html><html><head><meta charset=\"utf-8\"><title>Strip {name}</title>{head}</head><body{bodyAttributes}><p>Strip {name}</p></body></html>");
            var window = new BrowserWindow(new Uri(file));
            try
            {
                OffscreenWindow.ShowInactive(window);
                await window.ExecuteScriptAsync("1");
                await Task.Delay(500);
                await window.RefreshAppTitleColourForReview();
                Check($"app-title-bar-{name}-colour",
                    window.AppTitleStripBackgroundForReview == strip && window.AppCaptionForegroundForReview == buttons,
                    $"strip={window.AppTitleStripBackgroundForReview}; buttons={window.AppCaptionForegroundForReview}; expected={strip}/{buttons}");
                Check($"app-title-bar-{name}-keeps-the-title",
                    window.Title == $"Strip {name}" && window.AppTitleStripTextCountForReview == 0,
                    $"title={window.Title}; texts={window.AppTitleStripTextCountForReview}");
            }
            finally
            {
                window.Close();
            }
        }

        var app = new BrowserWindow(page);
        try
        {
            OffscreenWindow.ShowInactive(app);

            string title = (await app.ExecuteScriptAsync("document.title")).Trim('"');
            await Task.Delay(300);
            Check("app-shows-the-site", title.Length > 0 && app.Title == title, $"page={title}; window={app.Title}");
            Check("app-has-no-panel", !app.PaneVisibleForReview && app.PageCardFlushForReview,
                $"pane={app.PaneVisibleForReview}; flush={app.PageCardFlushForReview}");

            string expected = WebApps.AppUserModelId(page);
            string? onApp = app.AppUserModelIdForReview;
            string? onBrowser = browser.AppUserModelIdForReview;
            Check("app-has-its-own-taskbar-identity", onApp == expected && onBrowser is null,
                $"app={onApp}; expected={expected}; browser={onBrowser}");

            Check("app-title-bar-has-no-text", app.AppTitleStripHeightForReview >= 24 && app.AppTitleStripTextCountForReview == 0,
                $"height={app.AppTitleStripHeightForReview}; texts={app.AppTitleStripTextCountForReview}");
            await CheckStripAsync("themed", "<meta name=\"theme-color\" content=\"#1e90ff\">", "", "#1e90ff", "#ffffff");
            await CheckStripAsync("plain", "", " style=\"background:#ffffff\"", "#ffffff", "#000000");

            await browser.SuspendHiddenAsync();
            app.AppWindow.Hide();
            await Task.Delay(HiddenFor);
            var clock = Stopwatch.StartNew();
            string answer = await app.ExecuteScriptAsync("1+1");
            long answerMs = clock.ElapsedMilliseconds;
            Check("app-page-never-suspended", app.SuspendedCount == 0 && answer == "2" && answerMs < AwakeAnswerMs,
                $"suspended={app.SuspendedCount}; answer={answer}; ms={answerMs}");
            OffscreenWindow.ShowInactive(app);

            string startMenu = Path.Combine(folder, "start-menu");
            string lnk = BrowserWindow.InstallAppForReview(page, "Self-check app", startMenu);
            Check("app-install-writes-the-entry", File.Exists(lnk) && new FileInfo(lnk).Length > 0, Path.GetFileName(lnk));

            if (context.TargetView is null || context.TargetView == Slug)
            {
                await Task.Delay(300);
                context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                    context.Run, app, "browser", Slug, "A site as an app", loaded, 0));
            }

            var closing = new BrowserWindow();
            OffscreenWindow.ShowInactive(closing);
            await closing.ExecuteScriptAsync("1+1");
            closing.CaptionPointerForReview(true);
            closing.Close();
            closing.CaptionPointerForReview(false);
            await Task.Delay(BrowserClosedFor);
            string after = await app.ExecuteScriptAsync("1+1");
            Check("app-outlives-the-browser-window", after == "2", $"answer={after}");
        }
        finally
        {
            app.Close();
        }

        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" | ", failures));
    }
}
