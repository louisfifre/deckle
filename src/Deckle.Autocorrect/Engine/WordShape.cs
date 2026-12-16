namespace Deckle.Autocorrect;

internal static class WordShape
{
    public static bool HasInternalUpper(string word)
    {
        bool anyLower = false;
        foreach (char c in word)
            if (char.IsLower(c)) { anyLower = true; break; }

        if (!anyLower)
            return false;

        for (int i = 1; i < word.Length; i++)
            if (char.IsUpper(word[i]))
                return true;
        return false;
    }

    public static bool IsTitleCase(string word)
    {
        if (word.Length < 2 || !char.IsUpper(word[0]))
            return false;
        bool anyLower = false;
        for (int i = 1; i < word.Length; i++)
        {
            if (char.IsUpper(word[i]))
                return false;
            if (char.IsLower(word[i]))
                anyLower = true;
        }
        return anyLower;
    }
}
