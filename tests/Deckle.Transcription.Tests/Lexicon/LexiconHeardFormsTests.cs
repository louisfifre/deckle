using Deckle.Transcription.Lexicon;
using Xunit;

namespace Deckle.Transcription.Tests.Lexicon;

[Trait("Category", "unit")]
public sealed class LexiconHeardFormsTests
{
    private static readonly Dictionary<string, List<string>> Heard = new()
    {
        ["Deckle"] = ["des cols", "décole", "Decal", "Deckel"],
        ["win-serv"] = ["Windsurf", "WinServe"],
        ["Kyutai"] = ["Q-Tai", "QT"],
        ["mere-ui"] = ["Mir UI"],
        ["T3 Code"] = ["tes trois codes"],
    };

    private static string Replace(string text) => Replace(text, out _);

    private static string Replace(string text, out int replacements) =>
        new LexiconHeardForms(Heard.Keys, Heard).Apply(text, out replacements);

    [Theory]
    [InlineData("j'ouvre des cols", "j'ouvre Deckle")]
    [InlineData("décole démarre", "Deckle démarre")]
    [InlineData("Decal et Deckel", "Deckle et Deckle")]
    [InlineData("sur Windsurf puis WinServe", "sur win-serv puis win-serv")]
    [InlineData("Q-Tai ou QT", "Kyutai ou Kyutai")]
    [InlineData("avec Mir UI", "avec mere-ui")]
    [InlineData("dans tes trois codes", "dans T3 Code")]
    public void AHeardFormBecomesItsWord(string heard, string written)
    {
        Assert.Equal(written, Replace(heard));
    }

    [Fact]
    public void TheMatchIgnoresCaseAndTheOutputTakesTheWordsSpelling()
    {
        Assert.Equal("Deckle et Deckle", Replace("DES COLS et decal"));
    }

    [Fact]
    public void AnAccentedVariantIsNotAHeardForm()
    {
        Assert.Equal("un décal", Replace("un décal"));
    }

    [Fact]
    public void APartOfALongerWordIsLeftAlone()
    {
        Assert.Equal("un décolleté et QTs", Replace("un décolleté et QTs"));
    }

    [Fact]
    public void AFormSpansTheSpacesBetweenItsWords()
    {
        Assert.Equal("T3 Code", Replace("tes  trois\tcodes"));
    }

    [Fact]
    public void PunctuationAroundAFormIsKept()
    {
        Assert.Equal("Deckle, puis (Kyutai). « mere-ui »", Replace("des cols, puis (Q-Tai). « Mir UI »"));
    }

    [Fact]
    public void TheLongestFormWinsWhenFormsOverlap()
    {
        var heard = new Dictionary<string, List<string>>
        {
            ["Code"] = ["codes"],
            ["T3 Code"] = ["tes trois codes"],
        };

        Assert.Equal("T3 Code et Code", new LexiconHeardForms(heard.Keys, heard).Apply("tes trois codes et codes", out _));
    }

    [Fact]
    public void EachReplacementIsCounted()
    {
        Replace("des cols, QT et rien", out int replacements);

        Assert.Equal(2, replacements);
    }

    [Fact]
    public void AFormEqualToItsWordIsHarmless()
    {
        var heard = new Dictionary<string, List<string>> { ["Deckle"] = ["Deckle", "deckle"] };
        var forms = new LexiconHeardForms(heard.Keys, heard);

        Assert.Equal("Deckle et Deckle", forms.Apply("Deckle et deckle", out int replacements));
        Assert.Equal(1, replacements);
    }

    [Fact]
    public void AnEmptyLexiconReturnsTheSameText()
    {
        const string text = "des cols";
        var forms = new LexiconHeardForms([], null);

        Assert.True(forms.IsEmpty);
        Assert.Same(text, forms.Apply(text, out int replacements));
        Assert.Equal(0, replacements);
    }

    [Fact]
    public void AWordWithoutFormsReplacesNothing()
    {
        var forms = new LexiconHeardForms(["Deckle"], new Dictionary<string, List<string>>());

        Assert.True(forms.IsEmpty);
        Assert.Equal("des cols", forms.Apply("des cols", out _));
    }

    [Fact]
    public void FormsOfAWordNoLongerInTheLexiconAreIgnored()
    {
        Assert.Equal("des cols", new LexiconHeardForms(["Kyutai"], Heard).Apply("des cols", out _));
    }

    [Fact]
    public void FormsAreTypedSeparatedByCommas()
    {
        Assert.Equal(["des cols", "Decal"], LexiconTerms.SplitForms(" des  cols , Decal,, decal "));
        Assert.Equal("des cols, Decal", LexiconTerms.JoinForms(["des cols", "Decal"]));
        Assert.Empty(LexiconTerms.SplitForms(""));
    }
}
