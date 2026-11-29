using Deckle.Browser.Views;

namespace Deckle.Browser.App;

// Generic cosmetic hiding (rules keyed by a class, as ##.walk-generic-ad), on a
// local page only. The engine in force holds, from AdblockWalk.LocalRule:
//   ##.walk-generic-ad, ##.walk-late-ad, ##.walk-excepted and
//   browser.test#@#.walk-excepted (an exception for this host).
// generic.html (served at https://browser.test/) has divs of class
// walk-generic-ad, walk-own and walk-excepted, and a script that adds a div of
// class walk-late-ad 1000 ms after load. Expected: the class rule and the late
// element are hidden, the page's own class and the excepted one stay shown.
internal static class GenericCosmeticWalk
{
    private const string Host = "browser.test";

    private const string Page =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>generic</title></head><body>"
        + "<div class=\"walk-generic-ad\" style=\"height:40px\">generic ad</div>"
        + "<div class=\"walk-own\" style=\"height:40px\">own</div>"
        + "<div class=\"walk-excepted\" style=\"height:40px\">excepted</div>"
        + "<script>setTimeout(function(){var d=document.createElement('div');d.className='walk-late-ad';"
        + "d.style.height='40px';d.textContent='late ad';document.body.appendChild(d);},1000);</script>"
        + "</body></html>";

    private const string Probe =
        "(function(){function d(c){var e=document.querySelector('.'+c);return e?getComputedStyle(e).display:'missing';}"
        + "return JSON.stringify({g:d('walk-generic-ad'),l:d('walk-late-ad'),o:d('walk-own'),x:d('walk-excepted')});})()";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        string pages = Path.Combine(context.OutputFolder, "pages");
        Directory.CreateDirectory(pages);
        await File.WriteAllTextAsync(Path.Combine(pages, "generic.html"), Page);
        browser.MapVirtualHost(Host, pages);

        await browser.NavigateAsync(new Uri($"https://{Host}/generic.html"));

        var clock = System.Diagnostics.Stopwatch.StartNew();
        long classAfter = -1;
        string g = "?", l = "?", o = "?", x = "?";
        while (clock.ElapsedMilliseconds < 8000)
        {
            string raw = await browser.ExecuteScriptAsync(Probe);
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Deserialize<string>(raw)!);
                System.Text.Json.JsonElement r = doc.RootElement;
                g = r.GetProperty("g").GetString()!;
                l = r.GetProperty("l").GetString()!;
                o = r.GetProperty("o").GetString()!;
                x = r.GetProperty("x").GetString()!;
            }
            catch (Exception) { }
            if (g == "none" && classAfter < 0) classAfter = clock.ElapsedMilliseconds;
            if (g == "none" && l == "none") break;
            await Task.Delay(100);
        }

        bool classHidden = g == "none";
        bool lateHidden = l == "none";
        bool ownShown = o != "none" && o != "missing" && o != "?";
        bool exceptedShown = x != "none" && x != "missing" && x != "?";
        bool pass = classHidden && lateHidden && ownShown && exceptedShown;
        string yn(bool b) => b ? "yes" : "no";
        await File.AppendAllTextAsync(measures,
            $"generic cosmetic: class rule hidden {yn(classHidden)} (after {classAfter} ms), late element hidden {yn(lateHidden)}, own element shown {yn(ownShown)}, excepted element shown {yn(exceptedShown)}: {(pass ? "pass" : "FAIL")}"
            + Environment.NewLine);
        if (!pass) throw new InvalidOperationException($"generic cosmetic hiding: class {g}, late {l}, own {o}, excepted {x}");
    }
}
