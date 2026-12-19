using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect.Lab;

public static class DomainPackBuilder
{
    public const double FloorFrequencyPerMillion = 0.2;

    private const double MaskingExclusionPerMillion = 20.0;
    private const double MaskingGrayZonePerMillion = 1.0;

    public static DomainPackDefinition FrItPack { get; } = new(
        "fr", "it",
        [
            "Lexique en français de l’informatique",
            "Lexique en français de l’Internet",
            "Lexique en français de la programmation",
        ]);

    public static DomainPackDefinition EnItPack { get; } = new(
        "en", "it",
        [
            "en:Computing",
            "en:Internet",
            "en:Software",
            "en:Programming",
        ]);

    public static int Run(
        string dumpPath, string baseLexiconPath, string outDir, string reportDir,
        DomainPackDefinition pack)
    {
        Directory.CreateDirectory(outDir);
        Directory.CreateDirectory(reportDir);

        var baseLexicon = FrequencyLexicon.LoadTsvGz(baseLexiconPath);
        var judgments = LoadJudgments(Path.Combine(reportDir, pack.JudgmentsFileName));
        var promotions = LoadPromotions(Path.Combine(reportDir, pack.FrequenciesFileName));

        Console.WriteLine($"Pack {pack.Id}: harvesting {Path.GetFileName(dumpPath)} ...");
        var harvest = HarvestForms(dumpPath, pack, baseLexicon);
        Console.WriteLine($"Pack {pack.Id}: {harvest.EntriesMatched:N0} entries matched, "
                        + $"{harvest.Candidates.Count:N0} candidate forms "
                        + $"({harvest.AlreadyInBase:N0} already in base, "
                        + $"{harvest.ShapeRejected:N0} shape rejects, "
                        + $"{harvest.ArtifactRejected:N0} table artifacts).");

        var alphabet = BuildAlphabet(baseLexicon);
        var shipped = new Dictionary<string, double>(StringComparer.Ordinal);
        var refused = new List<(string Form, double Cost)>();
        var gray = new List<(string Form, double Cost, string Verdict, string Note)>();

        foreach (string form in harvest.Candidates)
        {
            double cost = MaskingCost(form, baseLexicon, alphabet);
            if (cost >= MaskingExclusionPerMillion)
            {
                refused.Add((form, cost));
                continue;
            }
            if (cost >= MaskingGrayZonePerMillion)
            {
                if (judgments.TryGetValue(form, out var judged))
                {
                    gray.Add((form, cost, judged.Admit ? "admit" : "exclude", judged.Note));
                    if (judged.Admit)
                        shipped[form] = FloorFrequencyPerMillion;
                }
                else
                {
                    gray.Add((form, cost, "pending", ""));
                }
                continue;
            }
            shipped[form] = FloorFrequencyPerMillion;
        }

        int promoted = 0;
        foreach (string form in shipped.Keys.ToList())
        {
            if (promotions.TryGetValue(form, out double opm) && opm > shipped[form])
            {
                shipped[form] = opm;
                promoted++;
            }
        }

        string packPath = Path.Combine(outDir, pack.FileName);
        LexiconBuilder.WriteLexicon(packPath, shipped);
        WriteReport(
            Path.Combine(reportDir, pack.ReportFileName),
            pack, harvest, shipped.Count, promoted, refused, gray);

        int pending = gray.Count(g => g.Verdict == "pending");

        new DomainPackManifest
        {
            Id = pack.Id,
            ShippedForms = shipped.Count,
            PromotedForms = promoted,
            RefusedAboveThreshold = refused.Count,
            RefusedByJudge = gray.Count(g => g.Verdict == "exclude"),
            PendingJudgment = pending,
            AlreadyInBaseLexicon = (int)harvest.AlreadyInBase,
        }.Write(Path.Combine(outDir, pack.ManifestFileName));
        Console.WriteLine($"Pack {pack.Id}: shipped {shipped.Count:N0} forms "
                        + $"({promoted:N0} frequency-promoted), "
                        + $"refused {refused.Count:N0} above threshold, "
                        + $"gray zone {gray.Count:N0} ({pending:N0} pending judgment).");
        Console.WriteLine($"  {Path.GetFileName(packPath),-24}{new FileInfo(packPath).Length,12:N0} bytes");
        return 0;
    }

    public static void MergeEffective(string baseLexiconPath, string packPath, string outPath)
    {
        var merged = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var (form, freq) in FrequencyLexicon.LoadTsvGz(baseLexiconPath).Entries)
            merged[form] = freq;
        foreach (var (form, freq) in FrequencyLexicon.LoadTsvGz(packPath).Entries)
            merged[form] = Math.Max(freq, merged.TryGetValue(form, out double prior) ? prior : 0.0);
        LexiconBuilder.WriteLexicon(outPath, merged);
    }

    private sealed record HarvestResult(
        SortedSet<string> Candidates,
        long EntriesMatched,
        long AlreadyInBase,
        long ShapeRejected,
        long ArtifactRejected);

    private static HarvestResult HarvestForms(
        string dumpPath, DomainPackDefinition pack, FrequencyLexicon baseLexicon)
    {
        var candidates = new SortedSet<string>(StringComparer.Ordinal);
        long matched = 0, alreadyInBase = 0, shapeRejected = 0, artifactRejected = 0;

        using var file = File.OpenRead(dumpPath);
        using var gz = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gz, Encoding.UTF8);

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (!Prefilter(line, pack))
                continue;

            using var doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            if (!MatchesPack(root, pack))
                continue;

            matched++;
            foreach (JsonElement candidate in SurfaceForms(root))
            {
                if (IsTableArtifact(candidate))
                {
                    artifactRejected++;
                    continue;
                }
                if (!TryNormalizeForm(FormText(candidate), out string form))
                {
                    shapeRejected++;
                    continue;
                }
                if (baseLexicon.Contains(form))
                {
                    alreadyInBase++;
                    continue;
                }
                candidates.Add(form);
            }
        }

        return new HarvestResult(
            candidates, matched, alreadyInBase, shapeRejected, artifactRejected);
    }

    private static bool Prefilter(string line, DomainPackDefinition pack)
    {
        foreach (string category in pack.Categories)
            if (line.Contains(category, StringComparison.Ordinal))
                return true;
        return false;
    }

    private static bool MatchesPack(JsonElement root, DomainPackDefinition pack)
    {
        if (!root.TryGetProperty("lang_code", out JsonElement lang)
            || lang.ValueKind != JsonValueKind.String
            || lang.GetString() != pack.Language)
            return false;

        if (HasPackCategory(root, pack))
            return true;

        if (root.TryGetProperty("senses", out JsonElement senses)
            && senses.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement sense in senses.EnumerateArray())
                if (HasPackCategory(sense, pack))
                    return true;
        }
        return false;
    }

    private static bool HasPackCategory(JsonElement element, DomainPackDefinition pack)
    {
        if (!element.TryGetProperty("categories", out JsonElement categories)
            || categories.ValueKind != JsonValueKind.Array)
            return false;

        foreach (JsonElement category in categories.EnumerateArray())
        {
            string? name = category.ValueKind switch
            {
                JsonValueKind.String => category.GetString(),
                JsonValueKind.Object when category.TryGetProperty("name", out JsonElement n)
                    && n.ValueKind == JsonValueKind.String => n.GetString(),
                _ => null,
            };
            if (name is not null && pack.Categories.Contains(name))
                return true;
        }
        return false;
    }

    private static IEnumerable<JsonElement> SurfaceForms(JsonElement root)
    {
        if (root.TryGetProperty("word", out JsonElement word)
            && word.ValueKind == JsonValueKind.String)
            yield return word;

        if (!root.TryGetProperty("forms", out JsonElement forms)
            || forms.ValueKind != JsonValueKind.Array)
            yield break;

        foreach (JsonElement entry in forms.EnumerateArray())
            if (entry.ValueKind == JsonValueKind.Object
                && entry.TryGetProperty("form", out JsonElement form)
                && form.ValueKind == JsonValueKind.String)
                yield return entry;
    }

    private static string FormText(JsonElement candidate) =>
        (candidate.ValueKind == JsonValueKind.String
            ? candidate.GetString()
            : candidate.GetProperty("form").GetString())!;

    private static bool IsTableArtifact(JsonElement candidate)
    {
        if (candidate.ValueKind != JsonValueKind.Object
            || !candidate.TryGetProperty("tags", out JsonElement tags)
            || tags.ValueKind != JsonValueKind.Array)
            return false;

        foreach (JsonElement tag in tags.EnumerateArray())
            if (tag.ValueKind == JsonValueKind.String
                && tag.ValueEquals("table-tags"))
                return true;
        return false;
    }

    private static bool TryNormalizeForm(string raw, out string form)
    {
        form = raw.Trim()
            .Replace('’', '\'')
            .ToLowerInvariant()
            .Normalize(NormalizationForm.FormC);
        if (form.Length < 2 || form[0] == '-' || form[^1] == '-')
            return false;
        foreach (char c in form)
            if (!char.IsLetter(c) && c is not '\'' and not '-')
                return false;
        return true;
    }

    private static char[] BuildAlphabet(FrequencyLexicon baseLexicon)
    {
        var chars = new SortedSet<char>();
        foreach (var (form, _) in baseLexicon.Entries)
            foreach (char c in form)
                chars.Add(c);
        return [.. chars];
    }

    private static double MaskingCost(string form, FrequencyLexicon baseLexicon, char[] alphabet)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { form };
        double mass = 0.0;

        void Probe(string variant)
        {
            if (seen.Add(variant))
                mass += baseLexicon.FrequencyOf(variant);
        }

        for (int i = 0; i < form.Length; i++)
            Probe(form.Remove(i, 1));

        for (int i = 0; i < form.Length - 1; i++)
        {
            char[] swapped = form.ToCharArray();
            (swapped[i], swapped[i + 1]) = (swapped[i + 1], swapped[i]);
            Probe(new string(swapped));
        }

        foreach (char c in alphabet)
        {
            for (int i = 0; i < form.Length; i++)
            {
                if (form[i] != c)
                    Probe(string.Concat(form.AsSpan(0, i), c.ToString(), form.AsSpan(i + 1)));
                Probe(form.Insert(i, c.ToString()));
            }
            Probe(form + c);
        }

        return mass;
    }

    private static Dictionary<string, (bool Admit, string Note)> LoadJudgments(string path)
    {
        var verdicts = new Dictionary<string, (bool, string)>(StringComparer.Ordinal);
        if (!File.Exists(path))
            return verdicts;

        foreach (string line in File.ReadLines(path, Encoding.UTF8))
        {
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 2 || cols[1] is not ("admit" or "exclude"))
                throw new InvalidDataException($"Malformed judgment line: {line}");
            verdicts[cols[0]] = (cols[1] == "admit", cols.Length > 2 ? cols[2] : "");
        }
        return verdicts;
    }

    private static Dictionary<string, double> LoadPromotions(string path)
    {
        var promotions = new Dictionary<string, double>(StringComparer.Ordinal);
        if (!File.Exists(path))
            return promotions;

        foreach (string line in File.ReadLines(path, Encoding.UTF8))
        {
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length != 2
                || !double.TryParse(cols[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double opm)
                || opm <= 0.0)
                throw new InvalidDataException($"Malformed promotion line: {line}");
            promotions[cols[0]] = opm;
        }
        return promotions;
    }

    private static void WriteReport(
        string path, DomainPackDefinition pack, HarvestResult harvest,
        int shippedCount, int promotedCount,
        List<(string Form, double Cost)> refused,
        List<(string Form, double Cost, string Verdict, string Note)> gray)
    {
        var sb = new StringBuilder();
        string Opm(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        int admitted = gray.Count(g => g.Verdict == "admit");
        int excluded = gray.Count(g => g.Verdict == "exclude");
        int pending = gray.Count(g => g.Verdict == "pending");

        sb.Append($"# Pack {pack.Id} — fabrication report\n\n");
        sb.Append($"Source: kaikki.org {pack.Language}wiktionary raw extraction (see NOTICE.md). ");
        sb.Append("Regenerated by the pack's maintenance gesture; deterministic ");
        sb.Append("over an unchanged dump and judgments file.\n\n");

        sb.Append("Categories:\n");
        foreach (string category in pack.Categories)
            sb.Append($"- {category}\n");
        sb.Append('\n');

        sb.Append("## Yield\n\n");
        sb.Append("| stage | count |\n|---|---|\n");
        sb.Append($"| entries matched | {harvest.EntriesMatched} |\n");
        sb.Append($"| forms rejected as table artifacts | {harvest.ArtifactRejected} |\n");
        sb.Append($"| forms rejected by shape | {harvest.ShapeRejected} |\n");
        sb.Append($"| forms already in base lexicon | {harvest.AlreadyInBase} |\n");
        sb.Append($"| candidate forms sanitized | {harvest.Candidates.Count} |\n");
        sb.Append($"| refused (masking ≥ {Opm(MaskingExclusionPerMillion)} opm) | {refused.Count} |\n");
        sb.Append($"| gray zone ({Opm(MaskingGrayZonePerMillion)}–{Opm(MaskingExclusionPerMillion)} opm) "
                + $"| {gray.Count} (admit {admitted}, exclude {excluded}, pending {pending}) |\n");
        sb.Append($"| shipped | {shippedCount} ({promotedCount} frequency-promoted, "
                + $"rest at floor {Opm(FloorFrequencyPerMillion)} opm) |\n\n");

        sb.Append("## Dilution indicator\n\n");
        sb.Append($"The pack brings {shippedCount} correctable forms; ");
        sb.Append($"{refused.Count + excluded} were refused to protect base corrections ");
        sb.Append($"({refused.Count} above the masking threshold, {excluded} judged out) ");
        sb.Append($"and {pending} stay withheld pending judgment.\n\n");
        sb.Append($"The same counts ship as `{pack.ManifestFileName}` beside the pack artifact — ");
        sb.Append("the machine-readable side the settings page reads.\n\n");

        sb.Append("## Refused above threshold\n\n");
        sb.Append("| form | masking cost (opm) |\n|---|---|\n");
        foreach (var (form, cost) in refused.OrderByDescending(r => r.Cost).ThenBy(r => r.Form, StringComparer.Ordinal))
            sb.Append($"| {form} | {Opm(cost)} |\n");
        sb.Append('\n');

        sb.Append("## Gray zone — judge worksheet\n\n");
        sb.Append($"Verdicts live in `{pack.JudgmentsFileName}` (`form<TAB>admit|exclude<TAB>note`); ");
        sb.Append("a pending form is withheld from the pack until judged.\n\n");
        sb.Append("| form | masking cost (opm) | verdict | note |\n|---|---|---|---|\n");
        foreach (var (form, cost, verdict, note) in
                 gray.OrderByDescending(g => g.Cost).ThenBy(g => g.Form, StringComparer.Ordinal))
            sb.Append($"| {form} | {Opm(cost)} | {verdict} | {note} |\n");

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }
}

public sealed record DomainPackDefinition(
    string Language, string Key, IReadOnlyList<string> Categories)
{
    public string Id => $"{Language}-{Key}";

    public string FileName => $"pack-{Id}.tsv.gz";
    public string ManifestFileName => $"pack-{Id}.manifest.json";
    public string ReportFileName => $"pack-{Id}.md";
    public string JudgmentsFileName => $"pack-{Id}.judgments.tsv";
    public string FrequenciesFileName => $"pack-{Id}.frequencies.tsv";
}
