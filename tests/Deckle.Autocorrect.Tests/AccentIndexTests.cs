using System.IO;
using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class AccentIndexTests
{
    private static AccentIndex Build(string tsv) =>
        AccentIndex.Build(FrequencyLexicon.LoadTsv(new StringReader(tsv)));

    [Fact]
    public void BucketsAccentedFormsUnderTheirFoldedKey()
    {
        var index = Build("école\t200\nélève\t30\nélevé\t25\n");

        var ecole = index.VariantsOf("ecole");
        Assert.Single(ecole);
        Assert.Equal("école", ecole[0].Form);
    }

    [Fact]
    public void VariantsAreSortedByFrequencyDescending()
    {
        var index = Build("élève\t30\nélevé\t25\n");

        var eleve = index.VariantsOf("eleve");
        Assert.Equal(2, eleve.Count);
        Assert.Equal("élève", eleve[0].Form);
        Assert.Equal("élevé", eleve[1].Form);
    }

    [Fact]
    public void PlainFormsWithoutDiacriticsAreExcluded()
    {
        var index = Build("marche\t85\nmarché\t90\n");

        var marche = index.VariantsOf("marche");
        Assert.Single(marche);
        Assert.Equal("marché", marche[0].Form);
    }

    [Fact]
    public void UnknownKeyReturnsEmpty()
    {
        var index = Build("école\t200\n");

        Assert.Empty(index.VariantsOf("inconnu"));
    }

    [Fact]
    public void CountIsTheNumberOfDistinctKeys()
    {
        var index = Build("école\t200\nélève\t30\nélevé\t25\n");

        Assert.Equal(2, index.Count);
    }
}
