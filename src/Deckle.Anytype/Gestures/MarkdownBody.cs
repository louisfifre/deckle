using System.Globalization;
using System.Text;

namespace Deckle.Anytype;

public static class MarkdownBody
{
    public enum EditStatus { Replaced, NotFound, Ambiguous }

    public readonly record struct SectionEdit(EditStatus Status, string Body, int MatchCount);

    public static SectionEdit ReplaceSection(string body, string heading, string content)
    {
        string target = NormalizeHeading(heading);
        string[] lines = body.Split('\n');
        var headings = ScanHeadings(lines);

        int matchLine = -1, matchLevel = 0, matchCount = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (headings[i] is not (int level, string text)) continue;
            if (!NormalizeHeading(text).Equals(target, StringComparison.OrdinalIgnoreCase)) continue;

            matchCount++;
            if (matchLine < 0) { matchLine = i; matchLevel = level; }
        }

        if (matchCount == 0) return new(EditStatus.NotFound, body, 0);
        if (matchCount > 1) return new(EditStatus.Ambiguous, body, matchCount);

        int end = SectionEnd(headings, matchLine, matchLevel);

        int contentEnd = end;
        while (contentEnd - 1 > matchLine && lines[contentEnd - 1].Trim().Length == 0)
            contentEnd--;

        var rebuilt = new List<string>(lines.Length);
        rebuilt.AddRange(lines[..(matchLine + 1)]);
        if (content.Length > 0)
        {
            string[] added = content.Replace("\r\n", "\n").Split('\n');
            bool crlf = body.Contains("\r\n", StringComparison.Ordinal);
            for (int i = 0; i < added.Length; i++)
            {
                bool followed = i < added.Length - 1 || contentEnd < lines.Length;
                rebuilt.Add(crlf && followed ? added[i] + "\r" : added[i]);
            }
        }
        rebuilt.AddRange(lines[contentEnd..]);

        return new(EditStatus.Replaced, string.Join('\n', rebuilt), 1);
    }

    public static bool SectionContentMatches(string body, string heading, string intendedContent)
    {
        if (!TryReadSection(body, heading, out string actual)) return false;
        return NormalizeBlock(ReindentLists(actual))
            .Equals(NormalizeBlock(ReindentLists(intendedContent)), StringComparison.Ordinal);
    }

    public static string PrepareForWrite(string markdown) =>
        EscapeUnderscores(ReindentLists(markdown.Replace("\r\n", "\n")));

    public static string ReindentLists(string markdown)
    {
        string[] lines = markdown.Split('\n');
        bool[] fenced = FenceMask(lines);
        var stack = new List<(int Written, int Rewritten)>();
        for (int i = 0; i < lines.Length; i++)
        {
            if (fenced[i]) continue;
            string line = lines[i];
            if (line.Trim().Length == 0) continue;

            int indent = IndentWidth(line, out int textStart);
            int marker = IsThematicBreak(line) ? 0 : ListMarkerLength(line, textStart);
            if (marker == 0)
            {
                if (indent == 0) stack.Clear();
                continue;
            }

            while (stack.Count > 0 && indent < stack[^1].Written) stack.RemoveAt(stack.Count - 1);
            if (stack.Count == 0 && indent >= 4) continue;
            int column = stack.Count == 0 ? 0 : stack[^1].Rewritten;
            stack.Add((indent + marker + 1, column + marker + 1));
            lines[i] = new string(' ', column) + line[textStart..];
        }
        return string.Join('\n', lines);
    }

    static bool IsThematicBreak(string line)
    {
        string bare = line.Replace(" ", "").Replace("\t", "");
        return bare.Length >= 3 && bare[0] is '-' or '*' or '_' && bare.All(c => c == bare[0]);
    }

    public static string EscapeUnderscores(string markdown)
    {
        string[] lines = markdown.Split('\n');
        bool[] fenced = FenceMask(lines);
        for (int i = 0; i < lines.Length; i++)
        {
            if (fenced[i] || lines[i].IndexOf('_') < 0) continue;

            string line = lines[i];
            var sb = new StringBuilder(line.Length + 8);
            int p = 0;
            while (p < line.Length)
            {
                char c = line[p];
                if (c == '\\' && p + 1 < line.Length)
                {
                    sb.Append(c).Append(line[p + 1]);
                    p += 2;
                    continue;
                }
                if (c == '`')
                {
                    int run = 1;
                    while (p + run < line.Length && line[p + run] == '`') run++;
                    int close = line.IndexOf(new string('`', run), p + run, StringComparison.Ordinal);
                    int end = close < 0 ? p + run : close + run;
                    sb.Append(line, p, end - p);
                    p = end;
                    continue;
                }
                if (AddressEnd(line, p) is int addressEnd)
                {
                    sb.Append(line, p, addressEnd - p);
                    p = addressEnd;
                    continue;
                }
                if (c == '_' && !InsideWord(line, p)) sb.Append('\\');
                sb.Append(c);
                p++;
            }
            lines[i] = sb.ToString();
        }
        return string.Join('\n', lines);
    }

    static bool InsideWord(string line, int p) =>
        p > 0 && p + 1 < line.Length && char.IsLetterOrDigit(line[p - 1]) && char.IsLetterOrDigit(line[p + 1]);

    static int? AddressEnd(string line, int p)
    {
        char c = line[p];
        if (c == '<')
        {
            int close = line.IndexOf('>', p + 1);
            if (close < 0) return null;
            ReadOnlySpan<char> inner = line.AsSpan(p + 1, close - p - 1);
            int colon = inner.IndexOf(':');
            bool scheme = colon >= 2 && char.IsAsciiLetter(inner[0])
                && inner[..colon].IndexOfAnyExcept(SchemeChars) < 0;
            return scheme && inner.IndexOfAny(' ', '<') < 0 ? close + 1 : null;
        }
        if (c == ']' && p + 1 < line.Length && line[p + 1] == '(')
        {
            int depth = 0;
            for (int q = p + 1; q < line.Length; q++)
            {
                if (line[q] == '(') depth++;
                else if (line[q] == ')' && --depth == 0) return q + 1;
            }
            return line.Length;
        }
        if ((p == 0 || !char.IsLetterOrDigit(line[p - 1]))
            && (StartsAt(line, p, "http://") || StartsAt(line, p, "https://") || StartsAt(line, p, "www.")))
        {
            int end = p;
            while (end < line.Length && !char.IsWhiteSpace(line[end])) end++;
            return end;
        }
        return null;
    }

    static readonly System.Buffers.SearchValues<char> SchemeChars =
        System.Buffers.SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789+.-");

    static bool StartsAt(string line, int p, string prefix) =>
        string.Compare(line, p, prefix, 0, prefix.Length, StringComparison.OrdinalIgnoreCase) == 0;

    static int IndentWidth(string line, out int textStart)
    {
        int width = 0;
        textStart = 0;
        while (textStart < line.Length && line[textStart] is ' ' or '\t')
        {
            width += line[textStart] == '\t' ? 4 : 1;
            textStart++;
        }
        return width;
    }

    static int ListMarkerLength(string line, int start)
    {
        if (start >= line.Length) return 0;
        int end = start;
        if (line[end] is '-' or '*' or '+') end++;
        else
        {
            while (end < line.Length && end - start < 9 && char.IsAsciiDigit(line[end])) end++;
            if (end == start || end >= line.Length || line[end] is not ('.' or ')')) return 0;
            end++;
        }
        return end < line.Length && line[end] == ' ' ? end - start : 0;
    }

    public static IReadOnlyList<string> HeadingTexts(string body)
    {
        var list = new List<string>();
        foreach (var heading in ScanHeadings(body.Split('\n')))
            if (heading is (_, string text))
                list.Add(NormalizeHeading(text));
        return list;
    }

    public static bool TryReadSection(string body, string heading, out string content)
    {
        content = "";
        string target = NormalizeHeading(heading);
        string[] lines = body.Split('\n');
        var headings = ScanHeadings(lines);

        int start = -1, level = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (headings[i] is (int l, string text)
                && NormalizeHeading(text).Equals(target, StringComparison.OrdinalIgnoreCase))
            {
                start = i; level = l; break;
            }
        }
        if (start < 0) return false;

        int end = SectionEnd(headings, start, level);
        content = string.Join('\n', lines[(start + 1)..end]);
        return true;
    }

    public static string Preamble(string body)
    {
        string[] lines = body.Split('\n');
        var headings = ScanHeadings(lines);
        for (int i = 0; i < lines.Length; i++)
            if (headings[i] is not null)
                return string.Join('\n', lines[..i]);
        return body;
    }

    public readonly record struct Section(int Level, string Heading, int ContentChars);

    public static IReadOnlyList<Section> Outline(string body)
    {
        var list = new List<Section>();
        string[] lines = body.Split('\n');
        var headings = ScanHeadings(lines);
        for (int i = 0; i < lines.Length; i++)
        {
            if (headings[i] is not (int level, string text)) continue;
            int end = SectionEnd(headings, i, level);
            int chars = Clean(string.Join('\n', lines[(i + 1)..end])).Length;
            list.Add(new Section(level, NormalizeHeading(text), chars));
        }
        return list;
    }

    public readonly record struct ChecklistItem(bool Done, string Label);

    public static IReadOnlyList<ChecklistItem> ChecklistItems(string body)
    {
        var items = new List<ChecklistItem>();
        string[] lines = body.Split('\n');
        bool[] fenced = FenceMask(lines);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (fenced[i] || !TryChecklistLine(line, out int box, out string label) || label.Length == 0) continue;
            items.Add(new ChecklistItem(line[box] != ' ', Unescape(label)));
        }
        return items;
    }

    public static string WithoutChecklistLines(string text)
    {
        string[] lines = text.Split('\n');
        bool[] fenced = FenceMask(lines);
        var kept = new List<string>(lines.Length);
        for (int i = 0; i < lines.Length; i++)
            if (fenced[i] || !TryChecklistLine(lines[i], out _, out _))
                kept.Add(lines[i]);
        return string.Join('\n', kept);
    }

    public static bool TryChecklistLine(string line, out int boxIndex, out string label)
    {
        boxIndex = -1;
        label = "";

        int p = 0;
        while (p < line.Length && (line[p] == ' ' || line[p] == '\t')) p++;

        if (p >= line.Length || (line[p] != '-' && line[p] != '*' && line[p] != '+'))
            return false;
        p++;

        if (p >= line.Length || line[p] != ' ') return false;
        p++;

        if (p + 2 >= line.Length || line[p] != '[' || line[p + 2] != ']')
            return false;

        char box = line[p + 1];
        if (box != ' ' && box != 'x' && box != 'X') return false;

        boxIndex = p + 1;
        label = line[(p + 3)..].Trim();
        return true;
    }

    public static string Clean(string text)
    {
        var kept = new List<string>();
        foreach (string raw in text.Split('\n'))
        {
            string line = Unescape(raw).TrimEnd();
            if (line.Length == 0 || line.Trim() == "---") continue;
            kept.Add(line);
        }
        return string.Join('\n', kept);
    }

    public static string FirstLine(string text)
    {
        string clean = Clean(text);
        if (clean.Length == 0) return "";
        string line = clean.Split('\n')[0].Trim();
        return line.TrimStart('#').Trim();
    }

    public static string DropTitle(string body, string name)
    {
        string wanted = NormalizeHeading(name);
        if (wanted.Length == 0) return body;

        string[] lines = body.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim().Length == 0) continue;
            if (TryHeading(lines[i], out int level, out string text)
                && level == 1
                && NormalizeHeading(text).Equals(wanted, StringComparison.Ordinal))
                return string.Join('\n', lines[(i + 1)..]);
            if (!TryHeading(lines[i], out _, out _)
                && NormalizeHeading(lines[i]).Equals(wanted, StringComparison.Ordinal))
                return string.Join('\n', lines[(i + 1)..]);
            break;
        }
        return body;
    }

    public static string DropSnippetHeader(string body)
    {
        string[] lines = body.Split('\n');
        var header = new List<string>();
        int end = -1;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0) continue;
            header.Add(line);
            if (line.EndsWith('…')) { end = i; break; }
        }
        if (end < 0) return body;

        List<string> rest = lines[(end + 1)..]
            .Select(l => l.Trim()).Where(l => l.Length > 0).Take(header.Count).ToList();
        if (rest.Count < header.Count) return body;
        for (int j = 0; j < header.Count - 1; j++)
            if (!rest[j].Equals(header[j], StringComparison.Ordinal)) return body;
        if (!rest[^1].StartsWith(header[^1].TrimEnd('…'), StringComparison.Ordinal)) return body;

        return string.Join('\n', lines[(end + 1)..]);
    }

    public const string JournalStampFormat = "yyyy-MM-dd HH:mm";

    public static IReadOnlyList<string> JournalEntries(string body)
    {
        var entries = new List<string>();
        StringBuilder? stamped = null;
        bool hasText = false;
        foreach (string line in Clean(body).Split('\n'))
        {
            if (line.Length == 0 || (stamped is null && IsJournalTitle(line))) continue;
            if (IsJournalStamp(line))
            {
                if (stamped is not null) entries.Add(stamped.ToString());
                stamped = new StringBuilder(line);
                hasText = false;
            }
            else if (stamped is null)
            {
                entries.Add(line);
            }
            else
            {
                stamped.Append(hasText ? "\n" : " · ").Append(line);
                hasText = true;
            }
        }
        if (stamped is not null) entries.Add(stamped.ToString());
        return entries;
    }

    static bool IsJournalTitle(string line) =>
        line.Equals("# Journal", StringComparison.Ordinal)
        || line.StartsWith("# Journal ", StringComparison.Ordinal);

    static bool IsJournalStamp(string line) =>
        line.Length == JournalStampFormat.Length
        && DateTime.TryParseExact(
            line, JournalStampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    static int SectionEnd((int Level, string Text)?[] headings, int headingLine, int level)
    {
        for (int i = headingLine + 1; i < headings.Length; i++)
            if (headings[i] is (int l, _) && l <= level) return i;
        return headings.Length;
    }

    static (int Level, string Text)?[] ScanHeadings(string[] lines)
    {
        bool[] fenced = FenceMask(lines);
        var headings = new (int Level, string Text)?[lines.Length];
        for (int i = 0; i < lines.Length; i++)
            if (!fenced[i] && TryHeading(lines[i], out int level, out string text))
                headings[i] = (level, text);
        return headings;
    }

    static bool[] FenceMask(string[] lines)
    {
        var mask = new bool[lines.Length];
        char fence = '\0';
        int fenceLength = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            int p = 0;
            while (p < line.Length && p < 3 && line[p] == ' ') p++;
            int run = 0;
            char c = p < line.Length ? line[p] : '\0';
            if (c is '`' or '~')
                while (p + run < line.Length && line[p + run] == c) run++;

            if (fence == '\0')
            {
                if (run >= 3 && !(c == '`' && line.IndexOf('`', p + run) >= 0))
                {
                    fence = c;
                    fenceLength = run;
                    mask[i] = true;
                }
                continue;
            }

            mask[i] = true;
            if (c == fence && run >= fenceLength && line[(p + run)..].Trim().Length == 0)
                fence = '\0';
        }
        return mask;
    }

    static bool TryHeading(string line, out int level, out string text)
    {
        level = 0; text = "";

        int p = 0;
        while (p < line.Length && p < 3 && line[p] == ' ') p++;

        int hashes = 0;
        while (p < line.Length && line[p] == '#') { hashes++; p++; }
        if (hashes is < 1 or > 6) return false;
        if (p < line.Length && line[p] != ' ' && line[p] != '\r') return false;

        level = hashes;
        text = StripClosingHashes(line[p..].Trim());
        return true;
    }

    static string StripClosingHashes(string text)
    {
        int end = text.Length;
        while (end > 0 && text[end - 1] == '#') end--;
        if (end == text.Length) return text;
        if (end == 0) return "";
        return text[end - 1] is ' ' or '\t' ? text[..end].TrimEnd() : text;
    }
    static string NormalizeHeading(string s) => Unescape(s).Trim();

    static string NormalizeBlock(string s)
    {
        var kept = new List<string>();
        foreach (string raw in s.Split('\n'))
        {
            string line = Unescape(raw).TrimEnd();
            if (line.Length > 0) kept.Add(line);
        }
        return string.Join('\n', kept);
    }

    public static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0) return s;

        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length && IsAsciiPunctuation(s[i + 1]))
            {
                sb.Append(s[i + 1]);
                i++;
            }
            else
            {
                sb.Append(s[i]);
            }
        }
        return sb.ToString();
    }

    static bool IsAsciiPunctuation(char c)
        => char.IsAscii(c) && (char.IsPunctuation(c) || char.IsSymbol(c));
}
