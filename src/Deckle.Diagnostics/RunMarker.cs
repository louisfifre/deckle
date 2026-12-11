using System.Globalization;

namespace Deckle.Diagnostics;

public static class RunMarker
{
    public const string FileName = "run.marker";

    private const char Separator = '|';

    public sealed record PreviousRun(string Session, int Pid, DateTimeOffset? StartedAt);

    public static PreviousRun? Begin(string directory, string session, int pid, DateTimeOffset now)
    {
        string path = Path.Combine(directory, FileName);
        PreviousRun? previous = Read(path);
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                path,
                string.Join(
                    Separator,
                    session,
                    pid.ToString(CultureInfo.InvariantCulture),
                    now.ToString("o", CultureInfo.InvariantCulture)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        return previous;
    }

    public static void End(string directory, string session)
    {
        string path = Path.Combine(directory, FileName);
        try
        {
            if (Read(path) is { } current
                && string.Equals(current.Session, session, StringComparison.Ordinal))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static PreviousRun? Read(string path)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new PreviousRun("unreadable", 0, null);
        }

        string[] parts = text.Trim().Split(Separator);
        if (parts.Length == 3
            && parts[0].Length > 0
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int pid)
            && DateTimeOffset.TryParse(
                parts[2],
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out DateTimeOffset startedAt))
        {
            return new PreviousRun(parts[0], pid, startedAt);
        }

        return new PreviousRun("unreadable", 0, null);
    }
}
