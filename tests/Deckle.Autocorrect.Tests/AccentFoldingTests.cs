using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class AccentFoldingTests
{
    [Fact]
    public void FoldStripsAccentsAndLowercases()
    {
        Assert.Equal("eleve", AccentFolding.Fold("Élève"));
        Assert.Equal("francais", AccentFolding.Fold("Français"));
    }

    [Fact]
    public void FoldExpandsLigatures()
    {
        Assert.Equal("oeuvre", AccentFolding.Fold("Œuvre"));
        Assert.Equal("oeuf", AccentFolding.Fold("œuf"));
        Assert.Equal("naevus", AccentFolding.Fold("nævus"));
    }

    [Fact]
    public void FoldFastPathLeavesPlainLowercaseUntouched()
    {
        const string s = "marche";
        Assert.Same(s, AccentFolding.Fold(s));
    }

    [Fact]
    public void StripDiacriticsPreservesCase()
    {
        Assert.Equal("Eleve", AccentFolding.StripDiacritics("Élève"));
        Assert.Equal("FRANCAIS", AccentFolding.StripDiacritics("FRANÇAIS"));
        Assert.Equal("Oeuvre", AccentFolding.StripDiacritics("Œuvre"));
    }

    [Fact]
    public void HasDiacriticsDetectsAccentsAndLigatures()
    {
        Assert.True(AccentFolding.HasDiacritics("déjà"));
        Assert.True(AccentFolding.HasDiacritics("École"));
        Assert.True(AccentFolding.HasDiacritics("cœur"));
    }

    [Fact]
    public void HasDiacriticsFalseForPlainAscii()
    {
        Assert.False(AccentFolding.HasDiacritics("ecole"));
        Assert.False(AccentFolding.HasDiacritics("MARCHE"));
    }
}
