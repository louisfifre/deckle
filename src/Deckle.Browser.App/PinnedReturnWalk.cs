using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Deckle.Browser.Views;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

internal static class PinnedReturnWalk
{
    private const int Presses = 30;

    private const int ToneAmplitude = 30;

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        (_, _, bool answered) = await PressesAsync(context, browser);

        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", "pinned-return", "The window with the pinned site shown", answered, 0));

        if (!answered)
            throw new InvalidOperationException($"pinned-return: no press was both awake and answered ({Presses} presses)");
    }

    public static async Task<(Guid Tab, Guid Site, bool Answered)> PressesAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string folder = context.OutputFolder;
        string pagesFolder = Path.Combine(folder, "pages");
        Directory.CreateDirectory(pagesFolder);
        string tabFile = Path.Combine(pagesFolder, "return-tab.html");
        string siteFile = Path.Combine(pagesFolder, "return-site.html");
        await File.WriteAllTextAsync(tabFile, Page("Return tab", "#1b4f72"));
        await File.WriteAllTextAsync(siteFile, Page("Return site", "#145a32", "<audio id=\"a\" src=\"return-tone.wav\" loop></audio>"));
        await File.WriteAllBytesAsync(Path.Combine(pagesFolder, "return-tone.wav"), Tone());

        browser.SetPaneOpen(true);
        Guid tab = await browser.OpenTabAsync(new Uri(tabFile));
        Guid site = browser.AddPinnedEntryForReview(new Uri(siteFile));
        await WaitUntil(() => browser.PinnedTileDrawnForReview(site), 5000, "the pinned tile drawn");
        if (!browser.ClickPinnedTileForReview(site)) throw new InvalidOperationException("the pinned tile offered no invoke");
        await browser.WaitAnswersForReviewAsync(site);

        if (!browser.SetMutedForReview(site, true)) throw new InvalidOperationException("the pinned site has no web view to mute");
        await browser.ExecuteScriptAsync("document.getElementById('a').play(); 0");
        bool plays = await Until(() => browser.MediaCardShownForReview, 4000);
        if (!plays)
        {
            await browser.CallDevToolsForReviewAsync("Runtime.evaluate",
                "{\"expression\":\"document.getElementById('a').play()\",\"userGesture\":true,\"awaitPromise\":true}");
            plays = await Until(() => browser.MediaCardShownForReview, 8000);
        }
        if (!plays) throw new InvalidOperationException("pinned-return: the pinned site's tone did not start");

        string jsonl = Path.Combine(folder, "pinned-return.jsonl");
        var results = new List<Press>();
        for (int i = 1; i <= Presses; i++)
        {
            await browser.SelectAsync(tab);
            await WaitUntil(() => browser.ShownInTreeForReview(tab, site), 5000, "the tab shown again");
            await Task.Delay(400);
            bool awake = browser.IsAwakeForReview(site);

            Press press = await TimePressAsync(browser, site, tab, i, awake);
            results.Add(press);
            await File.AppendAllTextAsync(jsonl, press.ToJson() + Environment.NewLine);
        }

        string summary = Summary(results);
        await File.AppendAllTextAsync(Path.Combine(folder, "measures.txt"), summary + Environment.NewLine);
        context.Step("browser/pinned-return " + summary);

        return (tab, site, results.Any(r => r.Awake && !r.TimedOut));
    }

    private static async Task<Press> TimePressAsync(BrowserWindow browser, Guid site, Guid tab, int index, bool awake)
    {
        RenderedPress r = await RenderedClock.PressToFrameAsync(
            () => browser.ClickPinnedTileForReview(site),
            () => browser.ShownInTreeForReview(site, tab));
        if (!r.Pressed) throw new InvalidOperationException("the pinned tile offered no invoke");
        return new Press(index, r.PressUtc, r.FrameUtc, r.Ms, r.Frames, r.FrameDurationMs, awake, r.TimedOut);
    }

    private static string Summary(List<Press> results)
    {
        double[] ms = [.. results.Where(r => !r.TimedOut).Select(r => r.Ms).Order()];
        int timedOut = results.Count(r => r.TimedOut);
        int asleep = results.Count(r => !r.Awake);
        if (ms.Length == 0)
            return $"pinned return: no press answered ({results.Count} presses, {timedOut} timed out, {asleep} not awake)";
        int rank = (int)Math.Ceiling(0.95 * ms.Length);
        return string.Create(CultureInfo.InvariantCulture,
            $"pinned return (invoke to first rendered frame with the site shown): p95 {ms[rank - 1]:0.0} ms (rank {rank} of {ms.Length}), worst {ms[^1]:0.0} ms, median {ms[ms.Length / 2]:0.0} ms, min {ms[0]:0.0} ms; {results.Count} presses, {timedOut} timed out, {asleep} not awake");
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > timeoutMs) throw new TimeoutException($"{what}: not there after {timeoutMs} ms");
            await Task.Delay(10);
        }
    }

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

    private static byte[] Tone()
    {
        const int rate = 22050, seconds = 2;
        int samples = rate * seconds;
        using var memory = new MemoryStream();
        using (var w = new BinaryWriter(memory, Encoding.ASCII, leaveOpen: true))
        {
            w.Write("RIFF"u8);
            w.Write(36 + samples * 2);
            w.Write("WAVEfmt "u8);
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(rate);
            w.Write(rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write("data"u8);
            w.Write(samples * 2);
            for (int i = 0; i < samples; i++)
                w.Write((short)(Math.Sin(2 * Math.PI * 440 * i / rate) * ToneAmplitude));
        }
        return memory.ToArray();
    }

    private static string Page(string title, string colour, string extra = "") =>
        $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title></head>"
        + $"<body style=\"margin:0;background:{colour};color:#fff;font-family:Segoe UI,sans-serif\">"
        + $"<h1 style=\"padding:48px\">{title}</h1>{extra}</body></html>";

    private sealed record Press(int I, DateTimeOffset PressUtc, DateTimeOffset? FrameUtc, double Ms, int Frames, double FrameDurationMs, bool Awake, bool TimedOut)
    {
        private static string Utc(DateTimeOffset? t) =>
            t is { } v ? v.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) : "";

        public string ToJson() => JsonSerializer.Serialize(new
        {
            i = I,
            pressUtc = Utc(PressUtc),
            frameUtc = Utc(FrameUtc),
            ms = Ms,
            frames = Frames,
            frameDurationMs = FrameDurationMs,
            awake = Awake,
            timedOut = TimedOut,
        });
    }
}
