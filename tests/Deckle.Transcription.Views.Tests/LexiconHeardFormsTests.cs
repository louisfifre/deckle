using Xunit;

namespace Deckle.Transcription.Views.Tests;

[Trait("Category", "integration")]
public sealed class LexiconHeardFormsTests : IDisposable
{
    private static TranscriptionSettings Stored => TranscriptionSettingsService.Instance.Current;

    public LexiconHeardFormsTests() => Restore();

    public void Dispose() => Restore();

    private static void Restore() => Stored.Lexicon = new LexiconSettings();

    [Fact]
    public void AWordShowsTheFormsStoredForIt()
    {
        Stored.Lexicon.Terms = ["Deckle", "WinUI"];
        Stored.Lexicon.HeardForms["Deckle"] = ["des cols", "Decal"];
        var vm = new TranscriptionViewModel();

        vm.Load();

        Assert.Equal("des cols, Decal", vm.LexiconWords.Single(r => r.Word == "Deckle").HeardAs);
        Assert.Equal("", vm.LexiconWords.Single(r => r.Word == "WinUI").HeardAs);
    }

    [Fact]
    public void TypedFormsAreSavedForTheirWord()
    {
        Stored.Lexicon.Terms = ["Deckle"];
        var vm = new TranscriptionViewModel();
        vm.Load();

        vm.LexiconWords.Single().HeardAs = "des cols ,  Decal,";

        Assert.Equal(["des cols", "Decal"], Stored.Lexicon.HeardForms["Deckle"]);
    }

    [Fact]
    public void RemovingAWordDropsItsForms()
    {
        Stored.Lexicon.Terms = ["Deckle", "WinUI"];
        Stored.Lexicon.HeardForms["Deckle"] = ["des cols"];
        var vm = new TranscriptionViewModel();
        vm.Load();

        vm.LexiconWords.Single(r => r.Word == "Deckle").RemoveCommand.Execute(null);

        Assert.Equal(["WinUI"], Stored.Lexicon.Terms);
        Assert.Empty(Stored.Lexicon.HeardForms);
    }

    [Fact]
    public void AnAddedWordStartsWithoutForms()
    {
        var vm = new TranscriptionViewModel();
        vm.Load();

        vm.NewLexiconWord = "Deckle";
        vm.AddLexiconWordCommand.Execute(null);

        Assert.Equal(["Deckle"], Stored.Lexicon.Terms);
        Assert.Empty(Stored.Lexicon.HeardForms);
    }
}
