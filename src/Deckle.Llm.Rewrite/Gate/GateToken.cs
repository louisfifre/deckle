using System.Globalization;
using System.Text;

namespace Deckle.Llm.Rewrite;

public readonly record struct GateToken(string Text, bool IsWord, string Normalized)
{
    public bool HasDigit
    {
        get
        {
            foreach (char c in Text)
                if (char.IsDigit(c)) return true;
            return false;
        }
    }
}

public static class GateTokenizer
{
    const char Apostrophe = '\'';
    const char CurlyApostrophe = '’';

    public static IReadOnlyList<GateToken> Tokenize(string text)
    {
        var tokens = new List<GateToken>();
        if (string.IsNullOrEmpty(text)) return tokens;

        int i = 0;
        int n = text.Length;
        var sb = new StringBuilder(24);

        while (i < n)
        {
            char c = text[i];

            if (char.IsWhiteSpace(c)) { i++; continue; }

            if (IsWordChar(c))
            {
                sb.Clear();
                while (i < n)
                {
                    c = text[i];
                    if (IsWordChar(c)) { sb.Append(c); i++; continue; }
                    if (c is Apostrophe or CurlyApostrophe) { sb.Append(Apostrophe); i++; continue; }
                    if (c == '-' && i + 1 < n && IsWordChar(text[i + 1])) { sb.Append(c); i++; continue; }
                    break;
                }
                string word = sb.ToString();
                tokens.Add(new GateToken(word, IsWord: true, Normalize(word)));
                continue;
            }

            char punct = c;
            int start = i;
            while (i < n && text[i] == punct) i++;
            string run = text[start..i];
            tokens.Add(new GateToken(run, IsWord: false, Normalize(run)));
        }

        return tokens;
    }

    static bool IsWordChar(char c) => char.IsLetterOrDigit(c);

    public static string Normalize(string text)
    {
        string decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (c is Apostrophe or CurlyApostrophe or '-') continue;
            if (c == 'œ') { sb.Append("oe"); continue; }
            if (c == 'æ') { sb.Append("ae"); continue; }
            sb.Append(c);
        }
        return sb.ToString();
    }
}
