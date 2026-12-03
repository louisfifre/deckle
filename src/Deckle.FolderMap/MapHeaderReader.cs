namespace Deckle.FolderMap;

// Reads the header of a file from its text, without a model, by what its
// kind of file declares at the top:
//   Markdown with front matter: name, description, version;
//   Markdown without: the first "#" heading as name, the first paragraph of
//     prose after it as description;
//   PowerShell: .SYNOPSIS (else .DESCRIPTION) of the first <# ... #> block;
//   other scripts: the comment lines at the top, after a shebang.
// A file that declares nothing has no header (null).
internal static class MapHeaderReader
{
    internal const int MaxDescription = 300;

    public static MapHeader? Read(string text, string extension) => extension switch
    {
        ".md" or ".mdc" => ReadMarkdown(text),
        ".ps1" or ".psm1" => ReadPowerShell(text),
        ".sh" or ".py" => ReadLeadingComments(text, ["#"]),
        ".js" or ".ts" => ReadLeadingComments(text, ["//"]),
        ".cmd" or ".bat" => ReadLeadingComments(text, ["::", "REM "]),
        _ => null,
    };

    private static MapHeader? ReadMarkdown(string text)
    {
        string[] lines = TextLines.Split(text);
        int start = 0;
        if (lines.Length >= 2 && lines[0].Trim() == "---")
        {
            FrontMatter front = FrontMatter.Parse(text);
            if (front.Has("name") || front.Has("description") || front.Has("version"))
                return Make(front["name"], Truncate(front["description"]), front["version"]);
            for (int i = 1; i < lines.Length; i++)
                if (lines[i].Trim() == "---") { start = i + 1; break; }
        }

        bool fenced = false;
        int heading = -1;
        for (int i = start; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd();
            if (line.TrimStart().StartsWith("```") || line.TrimStart().StartsWith("~~~")) { fenced = !fenced; continue; }
            if (fenced) continue;
            if (line.StartsWith("# ")) { heading = i; break; }
        }
        if (heading < 0) return null;
        string name = lines[heading][2..].Trim().TrimEnd('#').Trim();
        if (name.Length == 0) return null;

        var paragraph = new List<string>();
        fenced = false;
        for (int i = heading + 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.StartsWith("```") || line.StartsWith("~~~")) { fenced = !fenced; if (paragraph.Count > 0) break; continue; }
            if (fenced) continue;
            if (line.Length == 0)
            {
                if (paragraph.Count > 0) break;
                continue;
            }
            if (line.StartsWith('#')) break;
            if (paragraph.Count == 0 && !IsProse(line)) continue;
            if (paragraph.Count > 0 && !IsProse(line)) break;
            paragraph.Add(line);
        }
        return Make(name, Truncate(paragraph.Count == 0 ? null : string.Join(' ', paragraph)), null);
    }

    // Not prose: a list item, a quote, a table, a tag, an image or a badge, an import.
    private static bool IsProse(string line) =>
        !(line[0] is '-' or '*' or '+' or '>' or '|' or '<' or '!' or '@' or ':' or '=')
        && !line.StartsWith("[![")
        && !(char.IsAsciiDigit(line[0]) && line.Contains(". "));

    private static MapHeader? ReadPowerShell(string text)
    {
        int open = text.IndexOf("<#", StringComparison.Ordinal);
        if (open < 0) return null;
        int close = text.IndexOf("#>", open + 2, StringComparison.Ordinal);
        if (close < 0) return null;

        string? synopsis = null, description = null;
        string? keyword = null;
        var body = new List<string>();
        foreach (string raw in TextLines.Split(text[(open + 2)..close]))
        {
            string line = raw.Trim();
            if (line.StartsWith('.') && line.Length > 1 && char.IsLetter(line[1]))
            {
                Close();
                keyword = line.Split([' ', '\t'], 2)[0].ToUpperInvariant();
                continue;
            }
            if (line.Length > 0) body.Add(line);
        }
        Close();
        return Make(null, Truncate(synopsis ?? description), null);

        void Close()
        {
            if (keyword is not null && body.Count > 0)
            {
                string joined = string.Join(' ', body);
                if (keyword == ".SYNOPSIS") synopsis ??= joined;
                else if (keyword == ".DESCRIPTION") description ??= joined;
            }
            body.Clear();
        }
    }

    private static MapHeader? ReadLeadingComments(string text, string[] prefixes)
    {
        string[] lines = TextLines.Split(text);
        int i = 0;
        if (lines.Length > 0 && lines[0].StartsWith("#!")) i = 1;
        while (i < lines.Length && lines[i].Trim().Length == 0) i++;

        var comment = new List<string>();
        for (; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            string? prefix = prefixes.FirstOrDefault(p => line.StartsWith(p, StringComparison.OrdinalIgnoreCase)
                || (p.EndsWith(' ') && line.Equals(p.TrimEnd(), StringComparison.OrdinalIgnoreCase)));
            if (prefix is null) break;
            string content = line[Math.Min(prefix.Length, line.Length)..].Trim();
            if (content.Length > 0) comment.Add(content);
        }
        return Make(null, Truncate(comment.Count == 0 ? null : string.Join(' ', comment)), null);
    }

    private static MapHeader? Make(string? name, string? description, string? version) =>
        name is null && description is null && version is null ? null : new MapHeader(name, description, version);

    // The first 300 characters, cut at a word, with an ellipsis.
    internal static string? Truncate(string? text)
    {
        if (text is null || text.Length <= MaxDescription) return text;
        int cut = text.LastIndexOf(' ', MaxDescription);
        return text[..(cut > 0 ? cut : MaxDescription)].TrimEnd() + "…";
    }
}
