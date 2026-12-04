using System.Diagnostics;
using System.Globalization;
using Deckle.Browser;
using Deckle.Browser.Views;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

// The window's own frame in the Browser self-check, on local pages only:
//   1. the caption buttons are hidden at rest, shown once the pointer
//      reaches the corner, hidden again once it has left (the corner zone's
//      handler, and the pointer's position stood in for: no pointer reaches
//      a window off every monitor); photographed shown (caption), where
//      they wear the inactive window's colours, this window never being
//      active;
//   2. F11 puts the window in full screen: the presenter asked for, the panel
//      gone, the page card flush with the edges; photographed (fullscreen);
//      F11 again brings all of it back;
//      the row's full-screen button does what F11 does;
//   3. the page's own full screen does the same, and its end ends the
//      window's (the handler of the engine's event: see the step);
//   4. a page longer than the window shows the engine's overlay scroll bars:
//      they take no width from the page;
//   5. a tab's line under the pointer shows its close cross (the line has no grip);
//      photographed with the pointer over a line (tab-hover);
//   5b. the panel's width set at its edge is kept in the session and bounded;
//   6. at rest the window does no work more often than once a second (the
//      quality rubric's D3.9): the 100 ms stall watch stops once nothing has
//      happened for 5 s, and a gesture starts it again.
// The presenter switch itself is recorded, never made (Presenter below): it
// would cover the maintainer's monitor. Each check is a line of checks.jsonl;
// a check that fails fails the walk with its words.
internal static class WindowWalk
{
    public static readonly string[] Slugs = ["caption", "fullscreen", "tab-hover"];

    /// <summary>The window's presenter switches, recorded in place of being
    /// made (BrowserWindow.SwitchPresenter).</summary>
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

        // 1. The caption buttons.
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

        // 2. F11.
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
        // F11 again in a later layout, as a person's second press always is: pressed
        // twice in one layout (the walk without its capture), the control leaves the
        // pane as wide as its rail (the trap told in BrowserWindow.FullScreen).
        await Task.Delay(100);
        browser.RunShortcut(ShortcutCommand.FullScreen);
        Check("fullscreen-key-leaves",
            !browser.IsFullScreen && Presenter.Last == false && browser.PaneVisibleForReview && !browser.PageCardFlushForReview,
            $"full={browser.IsFullScreen}; presenter={Presenter.Last}; pane={browser.PaneVisibleForReview}; flush={browser.PageCardFlushForReview}");

        await Task.Delay(300);
        Check("fullscreen-leaves-the-panel-as-it-was", browser.PaneStateForReview == paneBefore,
            $"before: {paneBefore} | after: {browser.PaneStateForReview}");

        // 2b. The row's buttons: toggle, full screen and capture on the left, back,
        // forward and reload on the right; the full-screen button runs F11's
        // path, and F11 brings the window back.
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

        // 3. The page's own full screen, through the handler of the engine's
        // event: the engine refuses requestFullscreen to this window ("not
        // granted", run as a click through the DevTools protocol, on file and
        // on https pages alike, seen 2026-11-29), most likely because it never
        // takes the focus.
        browser.PageFullScreenForReview(true);
        Check("fullscreen-page-enters",
            browser.IsFullScreen && browser.FullScreenByPageForReview && Presenter.Last == true && !browser.PaneVisibleForReview,
            $"via handler; full={browser.IsFullScreen}; byPage={browser.FullScreenByPageForReview}; presenter={Presenter.Last}");
        // The page leaves 50 ms later, quicker than any double press: the
        // control leaves its pane as wide as the rail when it is hidden and
        // shown again within one layout (seen 2026-11-29), which no person can
        // reach.
        await Task.Delay(50);
        browser.PageFullScreenForReview(false);
        Check("fullscreen-page-leaves", !browser.IsFullScreen && Presenter.Last == false && browser.PaneVisibleForReview,
            $"via handler; full={browser.IsFullScreen}; presenter={Presenter.Last}");
        await Task.Delay(300);
        Check("fullscreen-page-leaves-the-panel-as-it-was", browser.PaneStateForReview == paneBefore,
            $"before: {paneBefore} | after: {browser.PaneStateForReview}");

        // 4. The scroll bars: a page twice the window's height, whose layout
        // width is the window's whole width when the bar overlays it.
        string scroll = await browser.ExecuteScriptAsync(
            "(() => { const d = document.createElement('div'); d.style.height = (innerHeight * 3) + 'px'; document.body.appendChild(d);"
            + " const w = innerWidth - document.documentElement.clientWidth; d.remove(); return w; })()");
        Check("scrollbars-overlay-the-page", scroll.Trim() == "0", $"widthTakenByBar={scroll}");

        // 5. A tab's line under the pointer: the close cross shows (the line
        // carries no grip; the cross is its only mark).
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

        // 5b. The panel's width: the end of a drag keeps it in the session
        // (a pointer drag is not made: no pointer moves a window off every
        // monitor), a fresh load reads it back, the bounds hold, and the grip
        // shows in the open pane only.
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

        // 6. The stall watch at rest, then after a gesture (Ctrl+B twice: the
        // panel folds and opens again, as it was). The two presses are apart:
        // pressed within one layout, the control keeps the open pane as wide
        // as the rail (as in step 3), and every later walk saw a rail's
        // content in an open pane.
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
