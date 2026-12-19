using System.IO;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect.Lab;

public static class PairModelTrainer
{
    private static readonly char[] SentenceBreaks = { '.', '!', '?', ';', ':', '…' };

    public static PairModel Train(
        TextReader corpus,
        FrequencyLexicon french,
        AccentIndex index,
        TrainerOptions? options = null)
    {
        var opts = options ?? new TrainerOptions();

        var model = new Dictionary<string, Dictionary<string, Dictionary<string, long>>>(StringComparer.Ordinal);

        long sentences = 0;
        long tokens = 0;
        long ambiguousOccurrences = 0;

        string? line;
        while ((line = corpus.ReadLine()) is not null)
        {
            foreach (string sentence in SplitSentences(line))
            {
                sentences++;
                string? prev = null;
                string? prevPrev = null;

                foreach (string raw in WordBoundaries.Tokenize(sentence))
                {
                    if (!HasLetter(raw))
                    {
                        prevPrev = prev;
                        prev = raw.ToLowerInvariant();
                        continue;
                    }

                    tokens++;
                    string token = raw.ToLowerInvariant();
                    string folded = AccentFolding.Fold(token);

                    if (IsAmbiguousAndContains(folded, token, french, index))
                    {
                        ambiguousOccurrences++;
                        string prevKey = prev ?? string.Empty;
                        Bump(model, folded, token, prevKey);
                        Bump(model, folded, token, string.Empty);
                        if (opts.MaxOrder >= 3 && prev is not null && prevPrev is not null)
                            Bump(model, folded, token, prevPrev + " " + prev);
                    }

                    prevPrev = prev;
                    prev = token;
                }
            }
        }

        long keptRows = Prune(model, opts);
        return new PairModel(
            model,
            new TrainerReport(sentences, tokens, ambiguousOccurrences, keptRows));
    }

    public static TrainerReport TrainToFile(
        TextReader corpus,
        FrequencyLexicon french,
        AccentIndex index,
        string path,
        TrainerOptions? options = null)
    {
        PairModel model = Train(corpus, french, index, options);
        model.SaveTsvGz(path);
        return model.Report;
    }

    private static bool IsAmbiguousAndContains(
        string folded, string token, FrequencyLexicon french, AccentIndex index)
    {
        var variants = index.VariantsOf(folded);
        bool bareIsWord = french.Contains(folded);
        int candidateCount = variants.Count + (bareIsWord ? 1 : 0);
        if (candidateCount < 2)
            return false;

        if (token == folded)
            return bareIsWord;

        foreach (var v in variants)
            if (v.Form == token)
                return true;
        return false;
    }

    private static void Bump(
        Dictionary<string, Dictionary<string, Dictionary<string, long>>> model,
        string folded, string variant, string prev)
    {
        if (!model.TryGetValue(folded, out var byVariant))
            model[folded] = byVariant = new Dictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
        if (!byVariant.TryGetValue(variant, out var byPrev))
            byVariant[variant] = byPrev = new Dictionary<string, long>(StringComparer.Ordinal);
        byPrev[prev] = byPrev.TryGetValue(prev, out long c) ? c + 1 : 1;
    }

    private static long Prune(
        Dictionary<string, Dictionary<string, Dictionary<string, long>>> model,
        TrainerOptions opts)
    {
        long kept = 0;
        foreach (var byVariant in model.Values)
        {
            foreach (var byPrev in byVariant.Values)
            {
                var toDrop = new List<string>();
                foreach (var (ctx, count) in byPrev)
                    if (ctx.Length != 0 && count < opts.MinPairCount)
                        toDrop.Add(ctx);
                foreach (string ctx in toDrop)
                    byPrev.Remove(ctx);

                CapBucket(byPrev, opts.MaxPrevPerSlot, trigram: false);
                CapBucket(byPrev, opts.MaxPrevPerSlot, trigram: true);

                kept += byPrev.Count;
            }
        }
        return kept;
    }

    private static void CapBucket(Dictionary<string, long> byPrev, int cap, bool trigram)
    {
        var ranked = new List<KeyValuePair<string, long>>();
        foreach (var kv in byPrev)
            if (kv.Key.Length != 0 && kv.Key.Contains(' ') == trigram)
                ranked.Add(kv);
        if (ranked.Count <= cap)
            return;
        ranked.Sort(static (a, b) => b.Value.CompareTo(a.Value));
        for (int i = cap; i < ranked.Count; i++)
            byPrev.Remove(ranked[i].Key);
    }

    private static IEnumerable<string> SplitSentences(string line)
    {
        int start = 0;
        for (int i = 0; i < line.Length; i++)
        {
            if (Array.IndexOf(SentenceBreaks, line[i]) >= 0)
            {
                string fragment = line[start..i];
                if (!string.IsNullOrWhiteSpace(fragment))
                    yield return fragment;
                start = i + 1;
            }
        }
        string tail = line[start..];
        if (!string.IsNullOrWhiteSpace(tail))
            yield return tail;
    }

    private static bool HasLetter(string token)
    {
        foreach (char c in token)
            if (char.IsLetter(c))
                return true;
        return false;
    }
}

public sealed record TrainerOptions
{
    public int MinPairCount { get; init; } = 3;

    public int MaxPrevPerSlot { get; init; } = 64;

    public int MaxOrder { get; init; } = 3;
}
