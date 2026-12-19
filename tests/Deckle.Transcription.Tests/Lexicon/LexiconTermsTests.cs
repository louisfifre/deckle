using Deckle.Transcription.Lexicon;
using Xunit;

namespace Deckle.Transcription.Tests.Lexicon;

[Trait("Category", "unit")]
public sealed class LexiconTermsTests
{
    [Fact]
    public void EntriesAreTrimmedAndInnerSpacesCollapsed()
    {
        Assert.Equal(["Ada Lovelace"], LexiconTerms.Merge(["  Ada \t  Lovelace "]));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AOneLetterTermIsDropped()
    {
        string oneLetter = new('A', LexiconTerms.MinTermLength - 1);

        Assert.Equal(["Deckle"], LexiconTerms.Merge([oneLetter, "Deckle"]));
    }

    [Fact]
    public void EmptyAndOverLongEntriesAreDropped()
    {
        string tooLong = new('a', LexiconTerms.MaxTermLength + 1);

        Assert.Equal(["Deckle"], LexiconTerms.Merge(["", "   ", tooLong, "Deckle"]));
    }

    [Fact]
    public void TheFirstSpellingOfACaseInsensitiveDuplicateWins()
    {
        IReadOnlyList<string> merged = LexiconTerms.Merge(["WinUI"], ["Winui", "Deckle"]);

        Assert.Equal(["WinUI", "Deckle"], merged);
    }

    [Fact]
    public void AMissingSourceIsSkipped()
    {
        Assert.Equal(["Deckle"], LexiconTerms.Merge(null, ["Deckle"]));
    }
}
