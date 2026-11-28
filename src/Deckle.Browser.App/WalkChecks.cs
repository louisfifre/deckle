using System.Globalization;
using System.Text.Json;

namespace Deckle.Browser.App;

// The walk's checks written as data: one JSON line per check in checks.jsonl of
// the output folder, for the scoring of a run to read. The detail holds counts
// only, never an address or a page title.
internal static class WalkChecks
{
    public const string FileName = "checks.jsonl";

    public static void Write(string outputFolder, string name, bool holds, string detail)
    {
        string line = JsonSerializer.Serialize(new
        {
            utc = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            check = name,
            holds,
            detail,
        });
        Directory.CreateDirectory(outputFolder);
        File.AppendAllText(Path.Combine(outputFolder, FileName), line + Environment.NewLine);
    }
}
