using System.Text.RegularExpressions;

namespace Deckle.Anytype;

internal static partial class ReportLines
{
    public const int LineChars = 120;

    const string ClosingWord = "Clôture";

    [GeneratedRegex(@"Journal (\d{4}-\d{2}-\d{2})")]
    private static partial Regex JournalDay();

    public static string? Day(string markdown) =>
        JournalDay().Match(markdown) is { Success: true } m ? m.Groups[1].Value : null;

    public static string? LastEntry(string markdown) =>
        MarkdownBody.JournalEntries(markdown).LastOrDefault()?.Split('\n')[0] is string line
            ? Clip(line)
            : null;

    public static string? ClosingEntry(string markdown)
    {
        foreach (ReportTime.Entry entry in ReportTime.Entries(markdown).Reverse())
            if (entry.Text.StartsWith(ClosingWord, StringComparison.Ordinal))
                return Clip(entry.Text.Split('\n')[0]);
        return null;
    }

    public static string Clip(string line) =>
        line.Length <= LineChars ? line : line[..LineChars] + "…";
}
