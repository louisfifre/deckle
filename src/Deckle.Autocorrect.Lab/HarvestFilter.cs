using System.Text;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect.Lab;

public static class HarvestFilter
{
    public const int MaxTokenLength = 24;

    public static bool IsHarvestableToken(string word)
    {
        if (word.Length < 2 || word.Length > MaxTokenLength)
            return false;

        if (!char.IsLetter(word[0]) || !char.IsLetter(word[^1]))
            return false;

        foreach (char c in word)
            if (!char.IsLetter(c) && c != '\'' && c != '-')
                return false;

        return true;
    }

    public static bool IsCorrectionPair(string original, string replacement) =>
        IsHarvestableToken(original) &&
        IsHarvestableToken(replacement) &&
        !string.Equals(original, replacement, StringComparison.Ordinal);

    public static bool IsUnknownWord(string word, FrequencyLexicon french)
    {
        if (!IsHarvestableToken(word))
            return false;

        string key = word.ToLowerInvariant().Normalize(NormalizationForm.FormC);
        return !french.Contains(key);
    }
}
