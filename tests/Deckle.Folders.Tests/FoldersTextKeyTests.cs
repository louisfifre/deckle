using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Deckle.Folders.Tests;

// A string read from code goes through FoldersText, which asks the resource
// map for the key as written. The catalog names an x:Uid string "Name.Text",
// and code reaches that entry only as "Name/Text": asked with the dot, the map
// finds nothing, and the string is empty in Release ("[!...]" in Debug). The
// Name heading in the bar's menus read "FilesHeaderName.Text" so, seen by the
// self-check of 4 December 2026. The views cannot run in a unit suite, so the
// sources and the catalog are read.
[Trait("Category", "regression")]
public sealed class FoldersTextKeyTests
{
    // A whole literal key: a prefix the code completes ("ContentBar_Sort_" + x)
    // is built at run time and left out.
    private static readonly Regex LiteralKey = new(
        @"\bFoldersText\.(?:Get|Format)\(\s*""(?<key>[^""]+)""\s*[,)]", RegexOptions.Compiled);

    [Fact]
    public void AKeyReadFromCodeNamesAnEntryOfTheCatalogAsTheMapReadsIt()
    {
        string views = Path.Combine(RepoRoot(), "src", "Deckle.Folders.Views");
        HashSet<string> entries = [.. XDocument.Load(Path.Combine(views, "Strings", "en-US", "Resources.resw"))
            .Root!.Elements("data").Select(d => (string)d.Attribute("name")!)];
        var failures = new List<string>();
        int keys = 0;

        foreach (string file in Directory.EnumerateFiles(views, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)) continue;
            foreach (Match match in LiteralKey.Matches(File.ReadAllText(file)))
            {
                string key = match.Groups["key"].Value;
                keys++;
                if (key.Contains('.'))
                    failures.Add($"{Path.GetFileName(file)}: \"{key}\" is read with a dot; code reads \"{key.Replace('.', '/')}\".");
                else if (!entries.Contains(key.Replace('/', '.')))
                    failures.Add($"{Path.GetFileName(file)}: \"{key}\" names no entry of Resources.resw.");
            }
        }

        Assert.True(keys > 0, "No key is read through FoldersText any more: this test guards nothing, move or remove it.");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
