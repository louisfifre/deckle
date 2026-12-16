using System.Globalization;

namespace Deckle.Paste;

internal static class PasteNames
{
    public static string Generated(DateTimeOffset moment, string extension) =>
        "paste-" + moment.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture) + extension;

    public static IEnumerable<string> Candidates(string folder, string name)
    {
        string stem = Path.GetFileNameWithoutExtension(name);
        string extension = Path.GetExtension(name);
        yield return Path.Combine(folder, name);
        for (int n = 2; ; n++)
            yield return Path.Combine(folder, $"{stem} ({n}){extension}");
    }

    public static bool IsTaken(string path) => File.Exists(path) || Directory.Exists(path);
}
