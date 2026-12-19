using System.Xml.Linq;
using Deckle.Catalog;
using Deckle.Settings;
using Xunit;

namespace Deckle.App.Tests;

// The Lexicon node of the settings rail as the resident app registers it: at the
// root, right after Dictation, present with either the transcription or the
// autocorrect module, holding the sections of the modules present in page order,
// and a search that finds each section's cards on the Lexicon page. The
// registration is the app's own (LexiconSettingsPage), run against the real
// registry and the real index; the sections are collected, never built.
[Trait("Category", "unit")]
[Collection("SettingsRegistry")]
public sealed class LexiconSettingsPageTests : IDisposable
{
    private readonly List<SettingsModuleDescriptor> _pages = [];
    private readonly List<LexiconContribution> _sections = [];
    private readonly List<string> _assemblies = [];

    public void Dispose()
    {
        foreach (SettingsModuleDescriptor page in _pages) SettingsModuleRegistry.Unregister(page.Id);
        foreach (string assembly in _assemblies)
            SettingsSearchIndex.RegisterPage(LexiconSettingsModule.PageTag, assembly, "", "", []);
    }

    private void Register(bool transcriptionPresent, bool autocorrectPresent) =>
        LexiconSettingsPage.Register(
            transcriptionPresent,
            autocorrectPresent,
            (page, _) =>
            {
                _pages.Add(page);
                SettingsModuleRegistry.Register(page);
            },
            (sections, assembly, entries) =>
            {
                _sections.AddRange(sections);
                _assemblies.Add(assembly);
                SettingsSearchIndex.RegisterPage(
                    LexiconSettingsModule.PageTag, assembly, Glyphs.Lexicon, "Lexicon",
                    [.. entries.Select(e => e with { LiteralLabel = e.LiteralLabel ?? Label(assembly, e.LabelKey + ".Header") })]);
            });

    [Theory]
    [InlineData(true, true, new[] { "transcription-words", "autocorrect-exclusions", "autocorrect-domains" })]
    [InlineData(true, false, new[] { "transcription-words" })]
    [InlineData(false, true, new[] { "autocorrect-exclusions", "autocorrect-domains" })]
    public void TheNodeIsTopLevelAndHoldsTheSectionsOfThePresentModules(
        bool transcriptionPresent, bool autocorrectPresent, string[] expected)
    {
        Register(transcriptionPresent, autocorrectPresent);

        SettingsModuleDescriptor node = Assert.Single(_pages);
        Assert.Equal("lexicon", node.Id);
        Assert.Null(node.ParentId);
        Assert.Equal(SettingsNavTier.Main, node.Tier);
        Assert.Equal("Lexicon", Label(node.OwningAssembly, node.LabelKey));
        Assert.Equal(expected, _sections.OrderBy(s => s.Order).Select(s => s.Id));
    }

    [Fact]
    public void WithNeitherModuleThereIsNoNodeAndNoSection()
    {
        Register(transcriptionPresent: false, autocorrectPresent: false);

        Assert.Empty(_pages);
        Assert.Empty(_sections);
    }

    [Fact]
    public void TheNodeSitsRightAfterDictationAndBeforeRewriting()
    {
        Assert.True(LexiconSettingsPage.Order > DictationSettingsPages.MicrophoneOrder);
        Assert.True(LexiconSettingsPage.Order < 200);
    }

    [Fact]
    public void ThePageTagResolvesToTheShellPageTheAutocorrectCardLeadsTo()
    {
        Assert.Equal(typeof(LexiconPage), Type.GetType(LexiconSettingsModule.PageTag));
        Assert.Equal(LexiconSettingsModule.PageTag, Autocorrect.Views.AutocorrectSettingsModule.LexiconPageTag);
    }

    [Theory]
    [InlineData("add a word", "LexiconAddCard")]
    [InlineData("favor", "LexiconBoostCard")]
    [InlineData("excluded words", "AutocorrectPage_Section_Exclusions")]
    [InlineData("lexical domains", "LexicalDomainsPage_Section_Domains")]
    public void SearchFindsEachSectionOnTheLexiconPage(string query, string cardTag)
    {
        Register(transcriptionPresent: true, autocorrectPresent: true);

        (IReadOnlyList<SettingSearchHit> hits, _) = SettingsSearchIndex.Search(query, 20);

        SettingSearchHit hit = Assert.Single(hits, h => h.CardTag == cardTag);
        Assert.Equal(LexiconSettingsModule.PageTag, hit.PageTag);
    }

    [Fact]
    public void WithoutAutocorrectTheSearchOffersNoExcludedWords()
    {
        Register(transcriptionPresent: true, autocorrectPresent: false);

        (IReadOnlyList<SettingSearchHit> hits, _) = SettingsSearchIndex.Search("excluded words", 20);

        Assert.DoesNotContain(hits, h => h.PageTag == LexiconSettingsModule.PageTag);
    }

    private static string Label(string assembly, string key)
    {
        string path = Path.Combine(RepoRoot(), "src", assembly, "Strings", "en-US", "Resources.resw");
        XElement data = XDocument.Load(path).Root!.Elements("data")
            .Single(d => (string)d.Attribute("name")! == key);
        return (string)data.Element("value")!;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
