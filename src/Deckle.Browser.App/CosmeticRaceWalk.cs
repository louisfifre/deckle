using Deckle.Browser.Views;

namespace Deckle.Browser.App;

// The race between a page and the cosmetic script, on local pages only. The
// engine in force holds the rule browser.test##.walk-ad (AdblockWalk.LocalRule)
// and the host browser.test is mapped to the walk's pages folder by AdblockWalk,
// which runs before this walk.
//
// race.html has a block of class walk-ad and, right after it, a script that
// records whether the block was already hidden when that first script ran. The
// page is loaded 20 times, each with its own query: the odd loads by the shell
// (NavigateAsync, as the address field does), the even ones by the page itself
// (location.href set from a script). The link a person follows is a navigation
// started by the page; no pointer is used here, so the link is followed by
// script, which reaches the same navigation. A load whose first script saw the
// block still shown is a load whose document was created before the browser
// process had the cosmetic script: a miss, and a failure.
internal static class CosmeticRaceWalk
{
    private const int Loads = 20;

    private const string Page =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>race</title></head><body>"
        + "<div class=\"walk-ad\" style=\"height:40px\">ad</div>"
        + "<script>window.__adHiddenAtParse = getComputedStyle(document.querySelector('.walk-ad')).display === 'none';</script>"
        + "</body></html>";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        string pages = Path.Combine(context.OutputFolder, "pages");
        var failures = new List<string>();

        Directory.CreateDirectory(pages);
        await File.WriteAllTextAsync(Path.Combine(pages, "race.html"), Page);
        browser.MapVirtualHost("browser.test", pages);

        int held = 0, missedByShell = 0, missedByPage = 0, unread = 0;
        for (int n = 1; n <= Loads; n++)
        {
            bool byShell = n % 2 == 1;
            bool ready;
            if (byShell)
            {
                ready = await browser.NavigateAsync(new Uri($"https://browser.test/race.html?n={n}"));
            }
            else
            {
                await browser.ExecuteScriptAsync($"location.href='race.html?n={n}'");
                ready = await WaitForLoadAsync(browser, n);
            }

            string hidden = await browser.ExecuteScriptAsync("window.__adHiddenAtParse");
            if (ready && hidden == "true") held++;
            else if (!ready || hidden != "false")
            {
                unread++;
                if (byShell) missedByShell++; else missedByPage++;
            }
            else if (byShell) missedByShell++;
            else missedByPage++;
        }

        bool pass = held == Loads;
        await File.AppendAllTextAsync(measures,
            $"cosmetic race: the hide rule held before the page's first script on {held} of {Loads} loads (10 by the shell, 10 by the page): {(pass ? "pass" : "FAIL")}"
            + (pass ? "" : $" (missed by the shell {missedByShell}, by the page {missedByPage}, unread {unread})")
            + Environment.NewLine);
        if (!pass) failures.Add($"the hide rule held on {held} of {Loads} loads (missed: shell {missedByShell}, page {missedByPage})");

        if (failures.Count > 0) throw new InvalidOperationException(string.Join("; ", failures));
    }

    private static async Task<bool> WaitForLoadAsync(BrowserWindow browser, int n)
    {
        string script = $"(location.search==='?n={n}'&&document.readyState==='complete')";
        DateTime limit = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < limit)
        {
            if (await browser.ExecuteScriptAsync(script) == "true") return true;
            await Task.Delay(15);
        }
        return false;
    }
}
