using System.Globalization;
using System.Text.Json;
using Deckle.Mail.Hub;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Mail.App;

// The Mail window at rest, for D3.3 of the Deckle Browser quality rubric (the memory of the Browser's
// own process against Deckle Mail's window at rest). Instrument only: nothing here is Mail's product.
//
// `--only mail/rest`: the window opens off screen on its built-in sample, the walk waits 20 s for it
// to settle, writes rest-started.jsonl (the UTC start of the hold), holds 60 s doing nothing on the
// interface thread, then writes rest.jsonl (start and end). The harness (scripts/bench/browser-line.ps1,
// step rest) reads the process's private working set from outside, three times during the hold, by the
// process whose command line names the output folder.
internal static class MailRestWalk
{
    public const string Slug = "rest";

    private const int SettleSeconds = 20;
    private const int HoldSeconds = 60;

    public static async Task RunAsync(MailWalkContext context, MailWindow mail)
    {
        string folder = context.OutputFolder;
        await Task.Delay(TimeSpan.FromSeconds(SettleSeconds));
        DateTime startUtc = DateTime.UtcNow;
        await File.AppendAllTextAsync(Path.Combine(folder, "rest-started.jsonl"),
            JsonSerializer.Serialize(new { window = 1, startUtc = Utc(startUtc) }) + Environment.NewLine);
        await Task.Delay(TimeSpan.FromSeconds(HoldSeconds));
        DateTime endUtc = DateTime.UtcNow;
        await File.AppendAllTextAsync(Path.Combine(folder, "rest.jsonl"),
            JsonSerializer.Serialize(new { window = 1, startUtc = Utc(startUtc), endUtc = Utc(endUtc), seconds = HoldSeconds }) + Environment.NewLine);
        context.Report.Surfaces.Add(await CaptureWindowFrameAsync(
            context.Run, mail, "mail", Slug, "The Mail window after the rest", true, 0));
    }

    private static string Utc(DateTime t) => t.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
}
