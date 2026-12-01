using System.Diagnostics;
using Deckle.Browser.Views;
using Deckle.Hosting.SelfCheck;

namespace Deckle.Browser.App;

// A site as an app (BrowserWindow.WebApp) in the Browser self-check, on the
// local page of the run:
//   1. the app's window shows the site alone: no panel, the page from edge to
//      edge, the page's title as the window's;
//   2. the window carries the app's own taskbar identity, the one its Start
//      menu entry carries, and the browser's window carries none;
//   3. its page is never suspended: the browser suspends what it hides, and
//      the app's window, hidden as a minimized one is, still answers at once;
//   4. installing writes the Start menu entry, here in a folder of the run:
//      the walk never writes the real Start menu;
//   5. photographed (app).
// Each check is a line of checks.jsonl; a check that fails fails the walk.
internal static class AppWindowWalk
{
    public const string Slug = "app";

    // Long enough for a suspend to land, as the browser's own takes well under it.
    private static readonly TimeSpan HiddenFor = TimeSpan.FromSeconds(2);

    // A page that is awake answers a script within this.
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

        var app = new BrowserWindow(page);
        try
        {
            OffscreenWindow.ShowInactive(app);

            // 1. The site alone.
            string title = (await app.ExecuteScriptAsync("document.title")).Trim('"');
            await Task.Delay(300);
            Check("app-shows-the-site", title.Length > 0 && app.Title == title, $"page={title}; window={app.Title}");
            Check("app-has-no-panel", !app.PaneVisibleForReview && app.PageCardFlushForReview,
                $"pane={app.PaneVisibleForReview}; flush={app.PageCardFlushForReview}");

            // 2. Its own button in the taskbar.
            string expected = WebApps.AppUserModelId(page);
            string? onApp = app.AppUserModelIdForReview;
            string? onBrowser = browser.AppUserModelIdForReview;
            Check("app-has-its-own-taskbar-identity", onApp == expected && onBrowser is null,
                $"app={onApp}; expected={expected}; browser={onBrowser}");

            // 3. Never suspended: hidden, then asked to answer.
            await browser.SuspendHiddenAsync();
            app.AppWindow.Hide();
            await Task.Delay(HiddenFor);
            var clock = Stopwatch.StartNew();
            string answer = await app.ExecuteScriptAsync("1+1");
            long answerMs = clock.ElapsedMilliseconds;
            Check("app-page-never-suspended", app.SuspendedCount == 0 && answer == "2" && answerMs < AwakeAnswerMs,
                $"suspended={app.SuspendedCount}; answer={answer}; ms={answerMs}");
            OffscreenWindow.ShowInactive(app);

            // 4. The Start menu entry.
            string startMenu = Path.Combine(folder, "start-menu");
            string lnk = BrowserWindow.InstallAppForReview(page, "Self-check app", startMenu);
            Check("app-install-writes-the-entry", File.Exists(lnk) && new FileInfo(lnk).Length > 0, Path.GetFileName(lnk));

            // 5. The window.
            if (context.TargetView is null || context.TargetView == Slug)
            {
                await Task.Delay(300);
                context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                    context.Run, app, "browser", Slug, "A site as an app", loaded, 0));
            }
        }
        finally
        {
            app.Close();
        }

        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" | ", failures));
    }
}
