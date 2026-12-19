using System.Globalization;
using System.Text.Json;

namespace Deckle.Browser.App;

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
