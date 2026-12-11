namespace Deckle.Autocorrect;

public static class EffectiveLexicon
{
    public static FrequencyLexicon Compose(
        FrequencyLexicon baseLexicon,
        IReadOnlyList<FrequencyLexicon> packs,
        IReadOnlyCollection<string>? exclusions = null)
    {
        bool hasExclusions = exclusions is { Count: > 0 };
        if (packs.Count == 0 && !hasExclusions)
            return baseLexicon;

        var merged = new Dictionary<string, double>(baseLexicon.Count, StringComparer.Ordinal);
        foreach (var (form, frequency) in baseLexicon.Entries)
            merged[form] = frequency;

        foreach (FrequencyLexicon pack in packs)
        {
            foreach (var (form, frequency) in pack.Entries)
            {
                if (!merged.TryGetValue(form, out double prior) || frequency > prior)
                    merged[form] = frequency;
            }
        }

        if (hasExclusions)
            foreach (string word in exclusions!)
                merged.Remove(word);

        return FrequencyLexicon.FromComposedEntries(merged);
    }
}
