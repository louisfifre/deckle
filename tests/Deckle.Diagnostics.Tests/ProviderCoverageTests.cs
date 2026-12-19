using System.Text.RegularExpressions;
using Xunit;

namespace Deckle.Diagnostics.Tests;

[Trait("Category", "contract")]
public sealed partial class ProviderCoverageTests
{
    [Fact]
    public void EveryProviderHasADoctrineTest()
    {
        string root = RepoRoot();
        string checkedTypes = string.Concat(
            Directory.EnumerateFiles(Path.Combine(root, "tests"), "*.cs", SearchOption.AllDirectories)
                .Select(File.ReadAllText)
                .Where(text => text.Contains("TemplateDoctrine.Violations(")));

        string[] unchecked_ = SourceFiles(root)
            .SelectMany(f => ProviderClass().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .Where(name => !Regex.IsMatch(checkedTypes, $@"typeof\((?:[\w.]+\.)?{name}\)"))
            .Distinct()
            .ToArray();

        Assert.True(unchecked_.Length == 0, "Providers without a doctrine test:\n" + string.Join("\n", unchecked_));
    }

    [Fact]
    public void EveryEventHasACaller()
    {
        string root = RepoRoot();
        var files = SourceFiles(root).Select(f => (Path: f, Lines: File.ReadAllLines(f))).ToArray();
        var orphans = new List<string>();

        foreach (var (path, lines) in files)
        {
            string text = string.Join("\n", lines);
            Match provider = AnyClass().Match(text);
            if (!provider.Success || !text.Contains("[Event(")) continue;

            foreach (Match declared in EventMethod().Matches(text))
            {
                string name = declared.Groups[1].Value;
                var call = new Regex($@"\.{name}\s*[(),]|Log\.{name}\b");
                bool called = files.Any(f => f.Lines.Any(l => call.IsMatch(l) && !(f.Path == path && l.Contains($"void {name}("))));
                if (!called) orphans.Add($"{provider.Groups[1].Value}.{name}");
            }
        }

        Assert.True(orphans.Count == 0, "Events without a caller:\n" + string.Join("\n", orphans));
    }

    private static IEnumerable<string> SourceFiles(string root)
    {
        string sep = Path.DirectorySeparatorChar.ToString();
        return Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }

    [GeneratedRegex(@"class\s+(\w+)\s*:\s*DeckleEventSource\b")]
    private static partial Regex ProviderClass();

    [GeneratedRegex(@"\bclass\s+(\w+)")]
    private static partial Regex AnyClass();

    [GeneratedRegex(@"\)\]\s*public\s+void\s+(\w+)\(")]
    private static partial Regex EventMethod();
}
