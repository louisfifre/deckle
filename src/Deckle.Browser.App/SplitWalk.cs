using System.Globalization;
using Deckle.Browser.Views;
using Windows.System;

namespace Deckle.Browser.App;

internal static class SplitWalk
{
    private const string FirstHost = "split-one.test";
    private const string SecondHost = "split-two.test";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string folder = context.OutputFolder;
        string pages = Path.Combine(folder, "pages");
        Directory.CreateDirectory(pages);
        foreach ((string file, string title, string colour) in new[]
                 {
                     ("split1.html", "Split one", "#1b4f72"),
                     ("split2.html", "Split two", "#145a32"),
                     ("split3.html", "Split three", "#7b241c"),
                 })
        {
            await File.WriteAllTextAsync(Path.Combine(pages, file),
                $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title></head>"
                + $"<body style=\"margin:0;background:{colour};color:#fff;font-family:Segoe UI,sans-serif\">"
                + $"<h1 style=\"padding:48px\">{title}</h1></body></html>");
        }
        browser.MapVirtualHost(FirstHost, pages);
        browser.MapVirtualHost(SecondHost, pages);

        var failures = new List<string>();
        void Record(string name, bool holds, string detail)
        {
            WalkChecks.Write(folder, name, holds, detail);
            if (!holds) failures.Add($"{name}: {detail}");
        }

        async Task<bool> Until(Func<bool> condition, int timeoutMs = 8000)
        {
            for (int waited = 0; !condition() && waited < timeoutMs; waited += 50) await Task.Delay(50);
            return condition();
        }

        static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        Guid first = await browser.OpenTabAsync(new Uri($"https://{FirstHost}/split1.html"));
        Guid second = await browser.OpenTabAsync(new Uri($"https://{SecondHost}/split2.html"));
        Guid third = await browser.OpenTabAsync(new Uri($"https://{FirstHost}/split3.html"));
        await browser.SelectAsync(first);

        IReadOnlyList<BrowserWindow.ReviewMenuEntry> menu = await browser.OpenTabMenuForReviewAsync(second);
        bool offered = menu.Any(e => e.AutomationId == "TabMenu_ShowBeside" && e.Drawn)
            && !menu.Any(e => e.AutomationId == "TabMenu_CloseSplit" && e.Drawn);
        bool chosen = offered && browser.ChooseMenuEntryForReview("TabMenu_ShowBeside");
        Record("split-show-beside-offered", chosen, $"offered={offered}; chosen={chosen}");
        browser.CloseMenusForReview();

        bool split = await Until(() => browser.SplitForReview() is { Active: true, LeftWidth: > 0, RightWidth: > 0 });
        await browser.WaitAnswersForReviewAsync(second);
        await Task.Delay(300);
        BrowserWindow.ReviewSplit state = browser.SplitForReview();
        double gap = Math.Abs(state.LeftWidth + state.RightWidth + state.DividerWidth - state.HostWidth);
        Record("split-two-pages-side-by-side",
            split && state.Left == first && state.Right == second && state.LeftVisible && state.RightVisible
            && state.DividerWidth > 0 && gap <= 2 && state.LineShown,
            $"active={state.Active}; leftVisible={state.LeftVisible}; rightVisible={state.RightVisible}; left={Number(state.LeftWidth)}; right={Number(state.RightWidth)}; divider={Number(state.DividerWidth)}; host={Number(state.HostWidth)}; gap={Number(gap)}");
        Record("split-both-tabs-selected", browser.ShowsSelectedForReview(first) && browser.ShowsSelectedForReview(second) && !browser.ShowsSelectedForReview(third),
            $"first={browser.ShowsSelectedForReview(first)}; second={browser.ShowsSelectedForReview(second)}; third={browser.ShowsSelectedForReview(third)}");

        menu = await browser.OpenTabMenuForReviewAsync(first);
        Record("split-close-offered-on-both",
            menu.Any(e => e.AutomationId == "TabMenu_CloseSplit" && e.Drawn) && !menu.Any(e => e.AutomationId == "TabMenu_ShowBeside" && e.Drawn),
            $"entries={menu.Count(e => e.Drawn)}");
        browser.CloseMenusForReview();

        bool focusable = browser.FocusSplitDividerForReview();
        browser.MoveSplitDividerForReview(VirtualKey.Right);
        await Task.Delay(300);
        double right = Share(browser);
        browser.MoveSplitDividerForReview(VirtualKey.Left);
        browser.MoveSplitDividerForReview(VirtualKey.Left);
        await Task.Delay(300);
        double left = Share(browser);
        browser.MoveSplitDividerForReview(VirtualKey.Home);
        await Task.Delay(300);
        double home = Share(browser);
        Record("split-divider-keyboard",
            focusable && Math.Abs(right - 0.55) < 0.01 && Math.Abs(left - 0.45) < 0.01 && Math.Abs(home - 0.5) < 0.01,
            $"focusable={focusable}; right={Number(right)}; left={Number(left)}; home={Number(home)}");

        string before = browser.AddressTextForReview;
        bool focused = await browser.FocusSplitPageForReviewAsync(second);
        await Task.Delay(300);
        string after = browser.AddressTextForReview;
        Record("split-address-follows-focus",
            focused && browser.ShownIsForReview(second) && before.Contains("split-one") && after.Contains("split-two") && browser.SplitForReview().Active,
            $"focused={focused}; before={before.Contains("split-one")}; after={after.Contains("split-two")}");

        await browser.SelectAsync(third);
        await Task.Delay(300);
        state = browser.SplitForReview();
        Record("split-third-tab-ends-it",
            !state.Active && browser.ShownInTreeForReview(third, first) && browser.ShownInTreeForReview(third, second)
            && !browser.ShowsSelectedForReview(first) && !browser.ShowsSelectedForReview(second),
            $"active={state.Active}; alone={browser.ShownInTreeForReview(third, first) && browser.ShownInTreeForReview(third, second)}");

        await browser.SelectAsync(first);
        browser.ShowBesideForReview(second);
        await Until(() => browser.SplitForReview().Active);
        browser.CloseTab(second);
        await Task.Delay(300);
        state = browser.SplitForReview();
        Record("split-closing-a-tab-ends-it",
            !state.Active && browser.ShownIsForReview(first) && browser.ShownInTreeForReview(first, second),
            $"active={state.Active}; firstShown={browser.ShownIsForReview(first)}");

        browser.CloseTab(first);
        browser.CloseTab(third);
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" | ", failures));
    }

    private static double Share(BrowserWindow browser)
    {
        BrowserWindow.ReviewSplit s = browser.SplitForReview();
        double total = s.LeftWidth + s.RightWidth;
        return total > 0 ? s.LeftWidth / total : 0;
    }
}
