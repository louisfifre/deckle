using System.Globalization;
using System.Text;

namespace Deckle.Autocorrect;

public static class WordBoundaries
{
    private const char Apostrophe = '\'';
    private const char RightSingleQuote = '’';

    private static readonly HashSet<string> ElisionPrefixes = new(StringComparer.Ordinal)
    {
        "l", "d", "j", "n", "m", "t", "s", "c",
        "qu", "jusqu", "lorsqu", "puisqu", "quoiqu",
    };

    public static bool IsWordChar(char c) =>
        char.IsLetter(c) || char.IsDigit(c) || c == '-';

    public static bool IsApostrophe(char c) =>
        c == Apostrophe || c == RightSingleQuote;

    public static bool IsElisionPrefix(string token) =>
        ElisionPrefixes.Contains(Fold(token));

    public static string DisplaySeparator(char boundary) =>
        IsApostrophe(boundary) ? string.Empty : boundary.ToString();

    public static IEnumerable<string> Tokenize(string text)
    {
        var sb = new StringBuilder();

        foreach (char c in text)
        {
            if (IsWordChar(c))
            {
                sb.Append(c);
                continue;
            }

            if (IsApostrophe(c))
            {
                if (sb.Length == 0)
                    continue;

                if (IsElisionPrefix(sb.ToString()))
                {
                    sb.Append(Apostrophe);
                    yield return sb.ToString();
                    sb.Clear();
                }
                else
                {
                    sb.Append(Apostrophe);
                }
                continue;
            }

            if (sb.Length > 0)
            {
                yield return sb.ToString();
                sb.Clear();
            }
        }

        if (sb.Length > 0)
            yield return sb.ToString();
    }

    private static string Fold(string s)
    {
        string lowered = s.ToLowerInvariant();
        string decomposed = lowered.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString();
    }
}
