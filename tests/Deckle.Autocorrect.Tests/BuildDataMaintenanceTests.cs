using System.IO;
using Deckle.Autocorrect;
using Deckle.Autocorrect.Lab;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "maintenance")]
public sealed class BuildDataMaintenanceTests
{
    [Fact(Explicit = true)]
    public void RegenerateLexicons()
    {
        string repo = FindRepoRoot();
        string rawDir = Path.Combine(repo, "artifacts", "autocorrect-data", "raw");
        string outDir = Path.Combine(repo, "src", "Deckle.Autocorrect", "Data");

        Assert.SkipUnless(
            File.Exists(Path.Combine(rawDir, "Lexique383.tsv"))
                && File.Exists(Path.Combine(rawDir, "count_1w.txt"))
                && File.Exists(Path.Combine(rawDir, "FranceTerme.xml")),
            $"Raw autocorrect sources absent under {rawDir} — run scripts/fetch-autocorrect-data.ps1 first.");

        int code = LexiconBuilder.Run(rawDir, outDir);
        Assert.Equal(0, code);

        var seed = AutocorrectLexiconArtifacts.LoadGlobalEnglishSeed(outDir);
        Assert.NotNull(seed);
        Assert.True(seed!.Contains("greenwashing"));
        Assert.False(seed.Contains("the"));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        Assert.SkipWhen(dir is null, "Could not locate the repo root (Directory.Packages.props).");
        return dir!.FullName;
    }
}
