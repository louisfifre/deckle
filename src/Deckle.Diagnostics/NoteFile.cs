using System.Globalization;

namespace Deckle.Diagnostics;

public static class NoteFile
{
    public const long DefaultMaxBytes = 64 * 1024;

    private const string Separator = " | ";

    public static void Append(string path, string line, DateTimeOffset now, long maxBytes = DefaultMaxBytes)
    {
        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var info = new FileInfo(path);
            if (info.Exists && info.Length > maxBytes) info.Delete();

            File.AppendAllText(
                path,
                $"{now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture)}{Separator}{line}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public readonly record struct Note(string At, string Text);

    public static IReadOnlyList<Note> Take(string path)
    {
        var notes = new List<Note>();
        string taken = path + ".taken";
        try
        {
            if (File.Exists(taken)) ReadAndDelete(taken, notes);
            if (File.Exists(path))
            {
                File.Move(path, taken);
                ReadAndDelete(taken, notes);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        return notes;
    }

    private static void ReadAndDelete(string path, List<Note> notes)
    {
        foreach (string line in File.ReadAllLines(path))
        {
            if (line.Length == 0) continue;
            int cut = line.IndexOf(Separator, StringComparison.Ordinal);
            notes.Add(cut < 0
                ? new Note(string.Empty, line)
                : new Note(line[..cut], line[(cut + Separator.Length)..]));
        }
        File.Delete(path);
    }
}