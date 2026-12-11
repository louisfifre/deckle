using System.IO;
using System.IO.Compression;
using System.Text;

namespace Deckle.Autocorrect;

public sealed class FrequencyLexicon : IFrequencyLexicon
{
    private readonly Dictionary<string, double> _map;

    private FrequencyLexicon(Dictionary<string, double> map, int skippedLines)
    {
        _map = map;
        SkippedLines = skippedLines;
    }

    public int SkippedLines { get; }

    public int Count => _map.Count;

    public bool Contains(string lowerForm) => _map.ContainsKey(lowerForm);

    public double FrequencyOf(string lowerForm) =>
        _map.TryGetValue(lowerForm, out double f) ? f : 0.0;

    public IEnumerable<KeyValuePair<string, double>> Entries => _map;

    public static FrequencyLexicon LoadTsv(TextReader reader)
    {
        var map = new Dictionary<string, double>(StringComparer.Ordinal);
        int skipped = 0;

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0 || line[0] == '#')
                continue;

            int tab = line.IndexOf('\t');
            if (tab <= 0 || tab == line.Length - 1)
            {
                skipped++;
                continue;
            }

            string form = line[..tab];
            if (!double.TryParse(
                    line[(tab + 1)..],
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out double freq))
            {
                skipped++;
                continue;
            }

            string key = form.ToLowerInvariant().Normalize(NormalizationForm.FormC);
            map[key] = map.TryGetValue(key, out double prior) ? prior + freq : freq;
        }

        return new FrequencyLexicon(map, skipped);
    }

    internal static FrequencyLexicon FromComposedEntries(Dictionary<string, double> map) =>
        new(map, skippedLines: 0);

    public static FrequencyLexicon LoadTsvGz(string path)
    {
        using var file = File.OpenRead(path);
        using var gz = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gz, Encoding.UTF8);
        return LoadTsv(reader);
    }
}
