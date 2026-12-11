using System.Diagnostics;
using System.Globalization;
using Deckle.Browser;
using Deckle.Browser.Views;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

internal static class WindowWalk
{
    public static readonly string[] Slugs = ["caption", "fullscreen", "tab-hover"];

    public static class Presenter
    {
        public static bool? Last { get; private set; }

        public static void Record(bool fullScreen) => Last = fullScreen;
    }

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser, bool loaded)
    {
        string folder = context.OutputFolder;
        var failures = new List<string>();

        void Check(string name, bool holds, string detail)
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

        bool Wants(string slug) => context.TargetView is null || context.TargetView == slug;

        Check("caption-hidden-at-rest", !browser.CaptionButtonsShown, $"shown={browser.CaptionButtonsShown}");
        browser.CaptionPointerForReview(inCorner: true);
        Check("caption-shown-under-pointer", browser.CaptionButtonsShown, $"shown={browser.CaptionButtonsShown}");
        if (Wants("caption"))
        {
            await Task.Delay(300);
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", "caption", "Caption buttons under the pointer", loaded, 0));
        }
        browser.CaptionPointerForReview(inCorner: false);
        bool hiddenAgain = await WaitUntil(() => !browser.CaptionButtonsShown);
        Check("caption-hidden-after-pointer-left", hiddenAgain, $"shown={browser.CaptionButtonsShown}");

        string paneBefore = browser.PaneStateForReview;
        browser.RunShortcut(ShortcutCommand.FullScreen);
        Check("fullscreen-key-enters",
            browser.IsFullScreen && Presenter.Last == true && !browser.PaneVisibleForReview && browser.PageCardFlushForReview,
            $"full={browser.IsFullScreen}; presenter={Presenter.Last}; pane={browser.PaneVisibleForReview}; flush={browser.PageCardFlushForReview}");
        if (Wants("fullscreen"))
        {
            await Task.Delay(600);
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", "fullscreen", "Full screen (F11)", loaded, 0));
        }
        await Task.Delay(100);
        browser.RunShortcut(ShortcutCommand.FullScreen);
        Check("fullscreen-key-leaves",
            !browser.IsFullScreen && Presenter.Last == false && browser.PaneVisibleForReview && !browser.PageCardFlushForReview,
            $"full={browser.IsFullScreen}; presenter={Presenter.Last}; pane={browser.PaneVisibleForReview}; flush={browser.PageCardFlushForReview}");

        await Task.Delay(300);
        Check("fullscreen-leaves-the-panel-as-it-was", browser.PaneStateForReview == paneBefore,
            $"before: {paneBefore} | after: {browser.PaneStateForReview}");

        string order = browser.ButtonRowOrderForReview;
        Check("button-row-order", order == "pane-toggle,full-screen,capture,back,forward,reload", order);
        bool invoked = browser.ClickFullScreenForReview();
        Check("fullscreen-button-enters", invoked && browser.IsFullScreen && Presenter.Last == true && !browser.PaneVisibleForReview,
            $"invoked={invoked}; full={browser.IsFullScreen}; presenter={Presenter.Last}");
        await Task.Delay(100);
        browser.RunShortcut(ShortcutCommand.FullScreen);
        Check("fullscreen-key-leaves-after-the-button", !browser.IsFullScreen && Presenter.Last == false && browser.PaneVisibleForReview,
            $"full={browser.IsFullScreen}; presenter={Presenter.Last}");
        await Task.Delay(300);
        Check("fullscreen-button-leaves-the-panel-as-it-was", browser.PaneStateForReview == paneBefore,
            $"before: {paneBefore} | after: {browser.PaneStateForReview}");

        browser.PageFullScreenForReview(true);
        Check("fullscreen-page-enters",
            browser.IsFullScreen && browser.FullScreenByPageForReview && Presenter.Last == true && !browser.PaneVisibleForReview,
            $"via handler; full={browser.IsFullScreen}; byPage={browser.FullScreenByPageForReview}; presenter={Presenter.Last}");
        await Task.Delay(50);
        browser.PageFullScreenForReview(false);
        Check("fullscreen-page-leaves", !browser.IsFullScreen && Presenter.Last == false && browser.PaneVisibleForReview,
            $"via handler; full={browser.IsFullScreen}; presenter={Presenter.Last}");
        await Task.Delay(300);
        Check("fullscreen-page-leaves-the-panel-as-it-was", browser.PaneStateForReview == paneBefore,
            $"before: {paneBefore} | after: {browser.PaneStateForReview}");

        string scroll = await browser.ExecuteScriptAsync(
            "(() => { const d = document.createElement('div'); d.style.height = (innerHeight * 3) + 'px'; document.body.appendChild(d);"
            + " const w = innerWidth - document.documentElement.clientWidth; d.remove(); return w; })()");
        Check("scrollbars-overlay-the-page", scroll.Trim() == "0", $"widthTakenByBar={scroll}");

        Guid tab = browser.Session.Tabs[0].Id;
        browser.HoverTabForReview(tab, true);
        bool underPointer = await WaitUntil(() => browser.TabCloseShownForReview(tab), 2000);
        Check("tab-close-shows-under-pointer", underPointer, $"underPointer={underPointer}");
        if (Wants("tab-hover"))
        {
            await Task.Delay(300);
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", "tab-hover", "A tab's line under the pointer", loaded, 0));
        }
        browser.HoverTabForReview(tab, false);

        bool gripOpen = browser.PanelGripShownForReview;
        double wide = browser.ResizePanelForReview(420);
        double keptWide = SessionStore.Load(browser.SessionPath).PanelWidth;
        double tooWide = browser.ResizePanelForReview(2000);
        double keptTooWide = SessionStore.Load(browser.SessionPath).PanelWidth;
        double tooNarrow = browser.ResizePanelForReview(10);
        double keptTooNarrow = SessionStore.Load(browser.SessionPath).PanelWidth;
        browser.ResizePanelForReview(PanelWidth.Default);
        Check("panel-width-kept-and-bounded",
            gripOpen && wide == 420 && keptWide == 420
            && tooWide == PanelWidth.Max && keptTooWide == PanelWidth.Max
            && tooNarrow == PanelWidth.Min && keptTooNarrow == PanelWidth.Min
            && browser.PanelWidthForReview == PanelWidth.Default,
            $"grip={gripOpen}; 420 -> {wide}/{keptWide}; 2000 -> {tooWide}/{keptTooWide}; 10 -> {tooNarrow}/{keptTooNarrow}");

        string paneBeforeToggle = browser.PaneStateForReview;
        var rest = Stopwatch.StartNew();
        bool stoppedAtRest = await WaitUntil(() => !browser.StallWatchRunningForReview, 9000);
        Check("d3.9-stall-watch-stops-at-rest", stoppedAtRest,
            $"running={browser.StallWatchRunningForReview}; waitedMs={rest.ElapsedMilliseconds}");
        browser.RunShortcut(ShortcutCommand.TogglePanel);
        bool runsAfterGesture = browser.StallWatchRunningForReview;
        await Task.Delay(300);
        browser.RunShortcut(ShortcutCommand.TogglePanel);
        await Task.Delay(300);
        Check("d3.9-stall-watch-runs-after-gesture", runsAfterGesture, $"running={runsAfterGesture}");
        Check("toggle-leaves-the-panel-as-it-was", browser.PaneStateForReview == paneBeforeToggle,
            $"before: {paneBeforeToggle} | after: {browser.PaneStateForReview}");

        await File.AppendAllTextAsync(Path.Combine(folder, "measures.txt"),
            string.Create(CultureInfo.InvariantCulture, $"window frame: {failures.Count} failed check(s){Environment.NewLine}"));
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" | ", failures));
    }
}
