using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect.Lab;

public static partial class LexiconBuilder
{
    private const double MorphalouEpsilonPerMillion = 0.001;

    private static readonly HashSet<string> GlobishStopWords = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "are", "as", "at", "be", "by", "for", "from",
        "in", "into", "is", "it", "its", "of", "on", "or", "the", "to",
        "with",
    };

    public static int Run(string rawDir, string outDir, bool withMorphalou = false)
    {
        Directory.CreateDirectory(outDir);

        string frenchOut = DataSet.FrenchPath(outDir);
        string englishOut = DataSet.EnglishPath(outDir);
        string globishOut = Path.Combine(outDir, AutocorrectLexiconArtifacts.GlobalEnglishSeedFileName);

        Console.WriteLine($"Raw  : {rawDir}");
        Console.WriteLine($"Out  : {outDir}");
        Console.WriteLine();

        string morphalouSource = withMorphalou
            ? Path.Combine(rawDir, "Morphalou3.1_CSV.csv")
            : "";
        if (withMorphalou && !File.Exists(morphalouSource))
            Console.WriteLine("Note: withMorphalou set but Morphalou3.1_CSV.csv is absent — "
                            + "run fetch-autocorrect-data.ps1 first. Building Lexique-only.");

        BuildFrench(Path.Combine(rawDir, "Lexique383.tsv"), morphalouSource, frenchOut);
        BuildEnglish(Path.Combine(rawDir, "count_1w.txt"), englishOut);

        var french = FrequencyLexicon.LoadTsvGz(frenchOut);
        BuildGlobalEnglishSeed(Path.Combine(rawDir, "FranceTerme.xml"), globishOut, french);

        SelfCheck(frenchOut, englishOut, globishOut);

        return 0;
    }
}
