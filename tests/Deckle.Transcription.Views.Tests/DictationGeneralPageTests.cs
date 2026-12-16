using System.Xml.Linq;
using Deckle.Catalog;
using Xunit;

namespace Deckle.Transcription.Views.Tests;

// Dictation > General as the search and the page's cards agree on it. A search
// hit lands on the card whose Tag equals the entry's LabelKey, and the composer
// stamps that Tag from the descriptor's LabelKey, so the entries and the
// manifests the page composes must name the same top-level cards. The strings of
// an entry must exist in the resw of the assembly it is registered under.
[Trait("Category", "unit")]
public class DictationGeneralPageTests
{
    // The manifests TranscriptionPage composes where they are always shown, in
    // page order.
    private static IEnumerable<string> ShownCards()
    {
        var vm = new TranscriptionViewModel();
        return vm.CutSettings
            .Concat(vm.StreamingSwitch)
            .Concat(vm.BehaviourSettings)
            .Concat(vm.RecordingLimitSettings)
            .Concat(vm.EncoderPrecisionSettings)
            .Concat(vm.ModelsDirectorySettingsManifest)
            .Concat(vm.ParakeetFolderSettings)
            .Concat(vm.UseGpuSettingsManifest)
            .Concat(new TranscriptionTelemetryViewModel().Settings)
            .Select(d => d.LabelKey);
    }

    // The silence and noise filtering fold: developer mode only, so never searched.
    private static IEnumerable<string> SilenceGuardCards()
    {
        var vm = new TranscriptionViewModel();
        return vm.SilenceGuardSettings.Select(d => d.LabelKey);
    }

    [Fact]
    public void EveryShownCardIsFoundByItsLabelKey()
    {
        string[] entries = SettingsSearch.Entries.Select(e => e.LabelKey).ToArray();

        Assert.Equal(ShownCards().OrderBy(k => k, StringComparer.Ordinal), entries.OrderBy(k => k, StringComparer.Ordinal));
    }

    [Fact]
    public void TheSilenceGuardCardsAreInNoSearchList()
    {
        string[] searched = SettingsSearch.Entries
            .Concat(SettingsSearch.LexiconEntries)
            .Select(e => e.LabelKey)
            .ToArray();

        foreach (string card in SilenceGuardCards())
            Assert.DoesNotContain(card, searched);
        Assert.DoesNotContain("TranscriptionSilenceGuardsFold", searched);
    }

    [Fact]
    public void TheOldPageNamesStillFindTheirCards()
    {
        SettingSearchEntry streaming = Entry("TranscriptionStreamingEnabledCard");
        SettingSearchEntry limit = Entry("RecordingLimitCard");

        Assert.Contains("transcription", streaming.Keywords);
        Assert.Contains("streaming", streaming.Keywords);
        Assert.Contains("recording", limit.Keywords);
    }

    [Fact]
    public void TheRecordingLimitSaysWhatOffMeansAndAnswersToCutOff()
    {
        Assert.False(Deckle.Audio.RecordingLimit.IsLimited(0));
        Assert.Equal("Off records until you stop.", ReadResw()["RecordingLimitCard.Description"]);

        string[] keywords = Entry("RecordingLimitCard").Keywords.ToArray();
        foreach (string word in new[] { "cut off", "stop", "length", "time", "minutes", "recording", "limit" })
            Assert.Contains(word, keywords);
    }

    [Fact]
    public void TheSpeechModelFolderIsItsOwnFolderSettingWithItsFilesState()
    {
        var vm = new TranscriptionViewModel();
        SettingDescriptor[] cards = vm.ParakeetFolderSettings.ToArray();
        Dictionary<string, string> resw = ReadResw();

        Assert.Equal(["TranscriptionParakeetFolderCard", "TranscriptionParakeetFilesCard"], cards.Select(c => c.LabelKey));
        Assert.Equal(SettingKind.Path, cards[0].Kind);
        Assert.True(((PathArgs)cards[0].Args!).ShowValue);
        Assert.Equal(vm.ParakeetModelDirectory, cards[0].GetValue());
        Assert.Equal(SettingKind.Editor, cards[1].Kind);
        Assert.Null(cards[1].Default);
        Assert.Equal("Speech model folder", resw["TranscriptionParakeetFolderCard.Header"]);
        Assert.Equal("Where the speech model's files are. Leave empty to use the models folder.",
            resw["TranscriptionParakeetFolderCard.Description"]);
        Assert.Contains("parakeet", Entry("TranscriptionParakeetFolderCard").Keywords);
        Assert.Contains("speech model", Entry("TranscriptionParakeetFolderCard").Keywords);
        Assert.Contains("folder", Entry("TranscriptionParakeetFolderCard").Keywords);
    }

    [Fact]
    public void KeywordsAreLowercase()
    {
        foreach (string keyword in SettingsSearch.Entries.Concat(SettingsSearch.LexiconEntries).SelectMany(e => e.Keywords))
            Assert.Equal(keyword.ToLowerInvariant(), keyword);
    }

    [Fact]
    public void EveryEntryHasItsWordsInThisAssembliesResw()
    {
        Dictionary<string, string> resw = ReadResw();
        var missing = SettingsSearch.Entries.Concat(SettingsSearch.LexiconEntries)
            .Select(e => e.LabelKey + ".Header")
            .Where(key => !resw.ContainsKey(key))
            .ToList();

        Assert.True(missing.Count == 0, "Missing from the Transcription Views Resources.resw: " + string.Join(", ", missing));
    }

    [Fact]
    public void TheNodeIsNamedDictationAndTheGeneralPageSaysWhatItIsFor()
    {
        Dictionary<string, string> resw = ReadResw();

        Assert.Equal("Dictation", resw["SettingsModuleNavLabel"]);
        Assert.Equal("Dictation", resw["TranscriptionPageHeader.Title"]);
        Assert.Equal("How you dictate, and how Deckle transcribes it.", resw["TranscriptionPageHeader.Description"]);
        Assert.Equal("While you speak", resw["TranscriptionPageWhileYouSpeakSection.Title"]);
        Assert.Equal("Segmentation", resw["TranscriptionPageSegmentationSection.Title"]);
        Assert.False(resw.ContainsKey("TranscriptionPageSegmentationSection.Caption"));
    }

    [Fact]
    public void TheRecordingsSectionIsOnTheGeneralPageAndNotOnDiagnostics()
    {
        Dictionary<string, string> resw = ReadResw();
        string root = RepoRoot();
        string page = File.ReadAllText(Path.Combine(root, "src", "Deckle.Transcription.Views", "TranscriptionPage.xaml"));
        string diagnostics = File.ReadAllText(Path.Combine(root, "src", "Deckle.Diagnostics.Logging.Views", "DiagnosticsPage.xaml"));
        string diagnosticsResw = File.ReadAllText(Path.Combine(root, "src", "Deckle.Diagnostics.Logging.Views", "Strings", "en-US", "Resources.resw"));

        Assert.Equal("Recordings", resw["TranscriptionPageRecordingsSection.Title"]);
        Assert.Contains("TranscriptionPageRecordingsSection", page);
        Assert.True(page.LastIndexOf("TranscriptionPageModelEngineSection", StringComparison.Ordinal)
            < page.IndexOf("TranscriptionPageRecordingsSection", StringComparison.Ordinal));
        Assert.Contains("GeneralCorpusExpander", SettingsSearch.Entries.Select(e => e.LabelKey));
        Assert.DoesNotContain("Corpus", diagnostics);
        Assert.DoesNotContain("DiagnosticsPageCorpusSection", diagnosticsResw);
    }

    [Fact]
    public void TheNodeKeepsItsModuleIdAndPageTag()
    {
        SettingsModuleDescriptor node = TranscriptionSettingsModule.Describe(order: 1);

        Assert.Equal("whisp", node.Id);
        Assert.Equal("whisp", TranscriptionSettingsModule.ModuleId);
        Assert.Equal("Deckle.Transcription.Views.TranscriptionPage, Deckle.Transcription.Views", node.PageTag);
        Assert.Null(node.ParentId);
    }

    private static SettingSearchEntry Entry(string labelKey) =>
        SettingsSearch.Entries.Single(e => e.LabelKey == labelKey);

    private static Dictionary<string, string> ReadResw()
    {
        string path = Path.Combine(RepoRoot(), "src", "Deckle.Transcription.Views", "Strings", "en-US", "Resources.resw");
        return XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? "", StringComparer.Ordinal);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
