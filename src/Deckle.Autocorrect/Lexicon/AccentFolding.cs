using System.Globalization;
using System.Text;

namespace Deckle.Autocorrect;

public static class AccentFolding
{
    public static string Fold(string s)
    {
        if (!NeedsFold(s, out bool needsLigature))
            return s;

        string ligatured = needsLigature ? FoldLigatures(s) : s;
        return StripAndLower(ligatured);
    }

    public static string StripDiacritics(string s)
    {
        if (!NeedsStrip(s, out bool needsLigature))
            return s;

        string ligatured = needsLigature ? FoldLigaturesPreservingCase(s) : s;
        return StripMarks(ligatured);
    }

    public static bool HasDiacritics(string s) => StripDiacritics(s) != s;

    private static bool NeedsFold(string s, out bool needsLigature)
    {
        needsLigature = false;
        bool needsWork = false;
        foreach (char c in s)
        {
            if (c is 'œ' or 'Œ' or 'æ' or 'Æ')
            {
                needsLigature = true;
                needsWork = true;
            }
            else if (c > 127 || char.IsUpper(c))
            {
                needsWork = true;
            }
        }
        return needsWork;
    }

    private static bool NeedsStrip(string s, out bool needsLigature)
    {
        needsLigature = false;
        bool needsWork = false;
        foreach (char c in s)
        {
            if (c is 'œ' or 'Œ' or 'æ' or 'Æ')
            {
                needsLigature = true;
                needsWork = true;
            }
            else if (c > 127)
            {
                needsWork = true;
            }
        }
        return needsWork;
    }

    private static string StripAndLower(string s)
    {
        string decomposed = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string StripMarks(string s)
    {
        string decomposed = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string FoldLigatures(string s)
    {
        var sb = new StringBuilder(s.Length + 2);
        foreach (char c in s)
        {
            switch (c)
            {
                case 'œ' or 'Œ': sb.Append("oe"); break;
                case 'æ' or 'Æ': sb.Append("ae"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    private static string FoldLigaturesPreservingCase(string s)
    {
        var sb = new StringBuilder(s.Length + 2);
        foreach (char c in s)
        {
            switch (c)
            {
                case 'œ': sb.Append("oe"); break;
                case 'Œ': sb.Append("Oe"); break;
                case 'æ': sb.Append("ae"); break;
                case 'Æ': sb.Append("Ae"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }
}
