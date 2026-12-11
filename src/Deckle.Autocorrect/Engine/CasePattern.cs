using System.Globalization;

namespace Deckle.Autocorrect;

public static class CasePattern
{
    public static string Apply(string typed, string replacement)
    {
        if (typed.Length == 0 || replacement.Length == 0)
            return replacement;

        bool firstUpper = char.IsUpper(typed[0]);

        if (firstUpper && (typed.Length == 1 || !HasUpperAfter(typed, 1)))
        {
            return string.Concat(
                replacement[0].ToString().ToUpperInvariant(),
                replacement.AsSpan(1));
        }

        if (typed.Length > 1 && IsAllUpper(typed))
            return replacement.ToUpperInvariant();

        return replacement;
    }

    private static bool HasUpperAfter(string s, int start)
    {
        for (int i = start; i < s.Length; i++)
            if (char.IsUpper(s[i]))
                return true;
        return false;
    }

    private static bool IsAllUpper(string s)
    {
        foreach (char c in s)
            if (char.IsLower(c))
                return false;
        return true;
    }
}
