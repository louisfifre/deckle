using System.IO;
using System.IO.Compression;
using System.Text;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect;

public sealed class PairModel
{
    private readonly Dictionary<string, Dictionary<string, Dictionary<string, long>>> _model;

    public PairModel(
        Dictionary<string, Dictionary<string, Dictionary<string, long>>> model,
        TrainerReport? report = null)
    {
        _model = model;
        Report = report ?? new TrainerReport(0, 0, 0, CountRows(model));
    }

    public TrainerReport Report { get; }

    public int SlotCount => _model.Count;

    public long RowCount => CountRows(_model);

    public long Bigram(string folded, string variant, string prev) =>
        _model.TryGetValue(folded, out var byVariant)
        && byVariant.TryGetValue(variant, out var byPrev)
        && byPrev.TryGetValue(prev, out long c) ? c : 0L;

    public long Unigram(string folded, string variant) =>
        Bigram(folded, variant, string.Empty);

    public IEnumerable<(string Folded, string Variant, string Prev, long Count)> Rows()
    {
        foreach (var (folded, byVariant) in _model)
            foreach (var (variant, byPrev) in byVariant)
                foreach (var (prev, count) in byPrev)
                    yield return (folded, variant, prev, count);
    }

    public static PairModel FromRows(
        IEnumerable<(string Folded, string Variant, string Prev, long Count)> rows)
    {
        var model = new Dictionary<string, Dictionary<string, Dictionary<string, long>>>(StringComparer.Ordinal);
        foreach (var (folded, variant, prev, count) in rows)
        {
            if (!model.TryGetValue(folded, out var byVariant))
                model[folded] = byVariant = new Dictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
            if (!byVariant.TryGetValue(variant, out var byPrev))
                byVariant[variant] = byPrev = new Dictionary<string, long>(StringComparer.Ordinal);
            byPrev[prev] = byPrev.TryGetValue(prev, out long prior) ? prior + count : count;
        }
        return new PairModel(model);
    }

    public void SaveTsvGz(string path)
    {
        using var file = File.Create(path);
        using var gz = new GZipStream(file, CompressionLevel.Optimal);
        using var writer = new StreamWriter(gz, new UTF8Encoding(false));
        foreach (var (folded, variant, prev, count) in Rows())
            writer.Write($"{folded}\t{variant}\t{prev}\t{count}\n");
    }

    public static PairModel LoadTsvGz(string path)
    {
        using var file = File.OpenRead(path);
        using var gz = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gz, Encoding.UTF8);
        return LoadTsv(reader);
    }

    public static PairModel LoadTsv(TextReader reader)
    {
        var rows = new List<(string, string, string, long)>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0)
                continue;
            string[] parts = line.Split('\t');
            if (parts.Length != 4)
                continue;
            if (!long.TryParse(parts[3], out long count))
                continue;
            rows.Add((parts[0], parts[1], parts[2], count));
        }
        return FromRows(rows);
    }

    private static long CountRows(Dictionary<string, Dictionary<string, Dictionary<string, long>>> model)
    {
        long n = 0;
        foreach (var byVariant in model.Values)
            foreach (var byPrev in byVariant.Values)
                n += byPrev.Count;
        return n;
    }
}

public sealed class BigramPairDisambiguator : IPairDisambiguator
{
    private readonly PairModel _model;
    private readonly DisambiguatorOptions _options;

    public BigramPairDisambiguator(PairModel model, DisambiguatorOptions? options = null)
    {
        _model = model;
        _options = options ?? new DisambiguatorOptions();
    }

    public BigramPairDisambiguator(
        IEnumerable<(string Folded, string Variant, string Prev, long Count)> rows,
        DisambiguatorOptions? options = null)
        : this(PairModel.FromRows(rows), options)
    {
    }

    public static BigramPairDisambiguator LoadTsvGz(string path, DisambiguatorOptions? options = null) =>
        new(PairModel.LoadTsvGz(path), options);

    public int SlotCount => _model.SlotCount;
    public long RowCount => _model.RowCount;

    public string? Choose(
        IReadOnlyList<string> leftContext,
        IReadOnlyList<AccentVariant> candidates,
        StageTrace? trace = null)
    {
        if (candidates.Count < 2)
            return null;

        string folded = AccentFolding.Fold(candidates[0].Form);

        int n = leftContext.Count;
        string? bigramKey = _options.MaxContextOrder >= 2 && n >= 1
            ? leftContext[n - 1]
            : null;
        string? trigramKey = _options.MaxContextOrder >= 3 && n >= 2
            ? leftContext[n - 2] + " " + leftContext[n - 1]
            : null;

        double rawSum = 0.0;
        double bestScore = double.NegativeInfinity, secondScore = double.NegativeInfinity;
        string? bestForm = null;

        foreach (var c in candidates)
        {
            long raw;
            if (trigramKey is not null && _model.Bigram(folded, c.Form, trigramKey) is var t and > 0)
                raw = t;
            else if (bigramKey is not null && _model.Bigram(folded, c.Form, bigramKey) is var b and > 0)
                raw = b;
            else
                raw = _model.Unigram(folded, c.Form);
            rawSum += raw;

            double score = raw + 1.0;
            if (c.Form == folded)
                score *= _options.LiteralBias;

            if (score > bestScore)
            {
                secondScore = bestScore;
                bestScore = score;
                bestForm = c.Form;
            }
            else if (score > secondScore)
            {
                secondScore = score;
            }
        }

        if (trace is not null)
        {
            double margin = secondScore > 0.0 ? bestScore / secondScore : double.PositiveInfinity;
            trace.Gauge("ctx_best", bestScore)
                 .Gauge("ctx_second", secondScore)
                 .Gauge("ctx_margin", margin)
                 .Gauge("ctx_margin_min", _options.MarginRatio)
                 .Gauge("ctx_evidence", rawSum)
                 .Gauge("ctx_evidence_min", _options.MinEvidence);
        }

        if (rawSum < _options.MinEvidence)
            return null;

        if (bestForm is null || bestScore < _options.MarginRatio * secondScore)
            return null;

        return bestForm;
    }
}

public sealed record DisambiguatorOptions
{
    public double MarginRatio { get; init; } = 10.0;

    public double LiteralBias { get; init; } = 2.0;

    public int MinEvidence { get; init; } = 5;

    public int MaxContextOrder { get; init; } = 3;
}
