using System.IO;
using Deckle.Autocorrect.Lab;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public sealed class MorphalouReaderTests
{
    private const string Sample =
        "Morphalou3.1 : Lexique morphologique\n" +
        "Total : … lemmes\n" +
        "LEMME;;;;;;;;;FLEXION;;;;;;;;\n" +
        "GRAPHIE;ID;CATÉGORIE;SOUS CATÉGORIE;LOCUTION;GENRE;AUTRES LEMMES LIÉS;PHONÉTIQUE;ORIGINES;GRAPHIE;ID;NOMBRE;MODE;GENRE;TEMPS;PERSONNE\n" +
        "capter;1;Verbe;;;;;k a p t e;src;capte;1;;indicative;;present;firstPerson\n" +
        ";;;;;;;;;captes;2;;indicative;;present;secondPerson\n" +
        "modèle;1;Nom commun;;;masculine;;m;src;modèle;1;singular;-;-;-;-\n" +
        ";;;;;;;;;modèles;2;plural;-;-;-;-\n" +
        "short;line\n";

    [Fact]
    public void ReadsTheInflectedFormColumnNotTheLemma()
    {
        var forms = MorphalouReader.ReadInflectedForms(new StringReader(Sample)).ToList();

        Assert.Equal(new[] { "capte", "captes", "modèle", "modèles" }, forms);
    }

    [Fact]
    public void ThrowsWhenNoHeaderIsPresent()
    {
        const string headerless = "just;some;preamble\nno columns here\n";
        Assert.Throws<InvalidOperationException>(
            () => MorphalouReader.ReadInflectedForms(new StringReader(headerless)).ToList());
    }
}
