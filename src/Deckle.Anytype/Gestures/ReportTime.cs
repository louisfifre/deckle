using System.Globalization;
using System.Text.RegularExpressions;

namespace Deckle.Anytype;

public static class ReportTime
{
    public const string AwaitingMark = "en attente de retour";
    public const string ClosingPrefix = "Clôture · temps réel ";

    public readonly record struct Entry(DateTime Stamp, string Text);

    public static IReadOnlyList<Entry> Entries(string body)
    {
        var entries = new List<Entry>();
        int stampLength = MarkdownBody.JournalStampFormat.Length;
        foreach (string entry in MarkdownBody.JournalEntries(body))
        {
            if (entry.Length < stampLength
                || !DateTime.TryParseExact(entry[..stampLength], MarkdownBody.JournalStampFormat,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime stamp))
                continue;
            string text = entry[stampLength..].TrimStart();
            if (text.StartsWith('·')) text = text[1..].TrimStart();
            entries.Add(new Entry(stamp, text));
        }
        return entries;
    }

    public static bool IsAwaiting(string text) =>
        text.TrimEnd().TrimEnd('.', '…', ' ').EndsWith(AwaitingMark, StringComparison.OrdinalIgnoreCase);

    public static TimeSpan Duration(IReadOnlyList<Entry> entries)
    {
        TimeSpan total = TimeSpan.Zero;
        for (int i = 0; i + 1 < entries.Count; i++)
        {
            if (IsAwaiting(entries[i].Text)) continue;
            TimeSpan gap = entries[i + 1].Stamp - entries[i].Stamp;
            if (gap > TimeSpan.Zero) total += gap;
        }
        return total;
    }

    public static double Hours(TimeSpan duration) => Math.Round(duration.TotalHours, 2);

    public static string Format(double hours) =>
        hours.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR"));

    public static string ClosingLine(double hours, string summary, bool corrected) =>
        $"{ClosingPrefix}{Format(hours)} h{(corrected ? " (corrigé)" : "")}. {summary.Trim()}";

    static readonly Regex ClosingFigure = new(
        "^" + Regex.Escape(ClosingPrefix) + @"(\d+(?:[.,]\d+)?) h", RegexOptions.CultureInvariant);

    public static double? RecordedHours(IReadOnlyList<Entry> entries) =>
        LastClosing(entries) is (_, double hours) ? hours : null;

    public static double TotalHours(IReadOnlyList<Entry> entries)
    {
        if (LastClosing(entries) is not (int index, double recorded))
            return Hours(Duration(entries));
        return Math.Round(recorded + Duration(entries.Skip(index + 1).ToList()).TotalHours, 2);
    }

    static (int Index, double Hours)? LastClosing(IReadOnlyList<Entry> entries)
    {
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Match m = ClosingFigure.Match(entries[i].Text);
            if (m.Success)
                return (i, double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture));
        }
        return null;
    }
}
