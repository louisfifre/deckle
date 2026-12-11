using System.IO;

namespace Deckle.Autocorrect;

public static class AutocorrectLexiconArtifacts
{
    public const string FrenchFileName = "lexicon-fr.tsv.gz";
    public const string PairBigramsFrenchFileName = "pair-bigrams-fr.tsv.gz";
    public const string GlobalEnglishSeedFileName = "lexicon-en-globish.tsv.gz";

    public static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "Data");

    public static FrequencyLexicon? LoadGlobalEnglishSeed(string dataDir)
    {
        string path = Path.Combine(dataDir, GlobalEnglishSeedFileName);
        return File.Exists(path) ? FrequencyLexicon.LoadTsvGz(path) : null;
    }
}
