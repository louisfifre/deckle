using System.Xml.Linq;
using Xunit;
using Deckle.Localization;

namespace Deckle.Setup.Tests;

public sealed class SetupStringMirrorTests
{
    [Fact]
    [Trait("Category", "regression")]
    public void Every_setup_code_key_has_an_identical_app_mirror()
    {
        string repo = FindRepoRoot();
        var setup = ReadEntries(Path.Combine(repo, "src", "Deckle.Setup", "Strings", "en-US", "Resources.resw"));
        var app   = ReadEntries(Path.Combine(repo, "src", "Deckle.App", "Strings", "en-US", "Resources.resw"));

        var codeKeys = setup.Where(entry => !entry.Key.Contains('.')).ToList();

        Assert.NotEmpty(codeKeys);

        var drift = codeKeys
            .Where(entry => !app.TryGetValue(entry.Key, out string? mirror) || mirror != entry.Value)
            .Select(entry => entry.Key)
            .ToList();

        Assert.Empty(drift);
    }

    private static Dictionary<string, string> ReadEntries(string path) =>
        XDocument.Load(path).Root!
            .Elements("data")
            .ToDictionary(
                data => (string)data.Attribute("name")!,
                data => (string?)data.Element("value") ?? "",
                StringComparer.Ordinal);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir.FullName;
    }
}
