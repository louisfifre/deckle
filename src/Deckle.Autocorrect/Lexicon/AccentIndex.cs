namespace Deckle.Autocorrect;

public sealed class AccentIndex
{
    private readonly Dictionary<string, AccentVariant[]> _buckets;

    private AccentIndex(Dictionary<string, AccentVariant[]> buckets) => _buckets = buckets;

    public int Count => _buckets.Count;

    public IReadOnlyList<AccentVariant> VariantsOf(string foldedLowerKey) =>
        _buckets.TryGetValue(foldedLowerKey, out var variants)
            ? variants
            : Array.Empty<AccentVariant>();

    public static AccentIndex Build(FrequencyLexicon lexicon)
    {
        var grouped = new Dictionary<string, List<AccentVariant>>(StringComparer.Ordinal);

        foreach (var (form, freq) in lexicon.Entries)
        {
            string folded = AccentFolding.Fold(form);
            if (folded == form)
                continue;

            if (!grouped.TryGetValue(folded, out var list))
                grouped[folded] = list = new List<AccentVariant>();
            list.Add(new AccentVariant(form, freq));
        }

        var buckets = new Dictionary<string, AccentVariant[]>(grouped.Count, StringComparer.Ordinal);
        foreach (var (key, list) in grouped)
        {
            list.Sort(static (a, b) => b.FrequencyPerMillion.CompareTo(a.FrequencyPerMillion));
            buckets[key] = list.ToArray();
        }

        return new AccentIndex(buckets);
    }
}
