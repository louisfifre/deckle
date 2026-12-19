using System.Text;

namespace Deckle.Transcription.Lexicon;

public static class LexiconTerms
{
    public const int MaxTermLength = 64;

    public const int MinTermLength = 2;

    public static IReadOnlyList<string> Merge(params IEnumerable<string>?[] sources)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var terms = new List<string>();
        foreach (IEnumerable<string>? source in sources)
        {
            if (source is null) continue;
            foreach (string? raw in source)
            {
                string term = Clean(raw);
                if (term.Length < MinTermLength || term.Length > MaxTermLength) continue;
                if (seen.Add(term)) terms.Add(term);
            }
        }

        return terms;
    }

    public static List<string> SplitForms(string? text) =>
        [.. Merge(string.IsNullOrEmpty(text) ? [] : text.Split(','))];

    public static string JoinForms(IEnumerable<string>? forms) =>
        forms is null ? string.Empty : string.Join(", ", forms);

    public static string Clean(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

        var builder = new StringBuilder(raw.Length);
        bool pendingSpace = false;
        foreach (char c in raw.Normalize(NormalizationForm.FormC))
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace) builder.Append(' ');
            pendingSpace = false;
            builder.Append(c);
        }

        return builder.ToString();
    }

    public static bool HasCapital(string term)
    {
        foreach (char c in term)
        {
            if (char.IsUpper(c)) return true;
        }

        return false;
    }
}
