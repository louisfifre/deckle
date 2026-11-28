using System.Text.Json;
using Deckle.Browser.Views;
using Deckle.Hosting.SelfCheck;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

// The history between windows, on local pages only. The main window visits A,
// a private window (kept in memory, never written) visits B and is closed, the
// main window visits C. Then the main window writes its history now and the file
// and the suggestions must hold A and C and not B.
//
// Ctrl+Shift+N is a key, and no real key is pressed here: the private window is
// made by the code the shortcut runs (new BrowserWindow(true)), shown off screen.
internal static class HistoryWalk
{
    private const string Host = "browser.test";

    private static string Page(string title) =>
        $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title></head>"
        + $"<body style=\"font-family:Segoe UI,sans-serif\"><h1>{title}</h1></body></html>";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        string pages = Path.Combine(context.OutputFolder, "pages");
        Directory.CreateDirectory(pages);
        foreach (string letter in new[] { "A", "B", "C" })
            await File.WriteAllTextAsync(Path.Combine(pages, $"hist-{letter.ToLowerInvariant()}.html"), Page($"History {letter}"));
        browser.MapVirtualHost(Host, pages);

        await browser.NavigateAsync(new Uri($"https://{Host}/hist-a.html"));
        await Task.Delay(500);

        var priv = new BrowserWindow(true);
        OffscreenWindow.ShowInactive(priv);
        await WaitUntilLoadedAsync(priv);
        await priv.NavigateAsync(new Uri($"https://{Host}/hist-b.html"));
        await Task.Delay(500);
        priv.Close();
        await Task.Delay(500);

        await browser.NavigateAsync(new Uri($"https://{Host}/hist-c.html"));
        await Task.Delay(800);

        browser.SaveHistoryForReview();
        var urls = new List<string>();
        string detail = "";
        try
        {
            using JsonDocument doc = JsonDocument.Parse(await File.ReadAllTextAsync(browser.HistoryPathForReview));
            Collect(doc.RootElement, urls);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            detail = ex.GetType().Name;
        }

        bool a = urls.Any(u => u.EndsWith("hist-a.html", StringComparison.Ordinal));
        bool b = urls.Any(u => u.EndsWith("hist-b.html", StringComparison.Ordinal));
        bool c = urls.Any(u => u.EndsWith("hist-c.html", StringComparison.Ordinal));
        IReadOnlyList<string> titles = browser.SuggestForReview("History");
        bool sa = titles.Contains("History A"), sb = titles.Contains("History B"), sc = titles.Contains("History C");
        bool pass = detail.Length == 0 && a && c && !b && sa && sc && !sb;

        await File.AppendAllTextAsync(measures,
            $"history between windows: the main window kept A and C, the private window wrote nothing (B absent from the file and the suggestions): {(pass ? "pass" : "FAIL")}"
            + $" (file A={a} B={b} C={c}; suggestions A={sa} B={sb} C={sc}{(detail.Length > 0 ? "; " + detail : "")}){Environment.NewLine}");
        if (!pass) throw new InvalidOperationException("history between windows: the file or the suggestions are not as expected");
    }

    private static void Collect(JsonElement e, List<string> into)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String: into.Add(e.GetString() ?? ""); break;
            case JsonValueKind.Array: foreach (JsonElement i in e.EnumerateArray()) Collect(i, into); break;
            case JsonValueKind.Object: foreach (JsonProperty p in e.EnumerateObject()) Collect(p.Value, into); break;
        }
    }
}
