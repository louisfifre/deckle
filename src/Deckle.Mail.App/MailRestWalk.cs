using System.Globalization;
using System.Text.Json;
using Deckle.Mail.Hub;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Mail.App;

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
