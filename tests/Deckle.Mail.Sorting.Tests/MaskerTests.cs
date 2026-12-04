using Deckle.Mail.Sorting.Extraction;
using Xunit;

namespace Deckle.Mail.Sorting.Tests;

[Trait("Category", "unit")]
public class MaskerTests
{
    private readonly Masker _masker = CorpusOwner.Masker();

    [Fact]
    public void TheEmailTheNameAndThePhoneAreReplacedAndComeBack()
    {
        var text = "Hello Camille Martin (CAMILLE@example.com), call 06 39 98 12 34; MARTIN Camille? No: Martin Camille.";

        var masked = _masker.Mask(text);

        Assert.DoesNotContain("example.com", masked);
        Assert.DoesNotContain("98 12", masked);
        Assert.Contains("[OWNER_EMAIL]", masked);
        Assert.Contains("[OWNER_NAME]", masked);
        Assert.Contains("[OWNER_PHONE]", masked);
        Assert.Equal(
            "Hello Camille Martin (camille@example.com), call 06 39 98 12 34; Camille Martin? No: Camille Martin.",
            _masker.Unmask(masked));
    }

    [Theory]
    [InlineData("06.39.98.12.34")]
    [InlineData("+33 6 39 98 12 34")]
    [InlineData("0639981234")]
    [InlineData("06-39-98-12-34")]
    [InlineData("+33 (0)6 39 98 12 34")]
    public void ThePhoneIsReplacedWhateverItsSeparators(string written)
    {
        Assert.Equal("Tel [OWNER_PHONE].", _masker.Mask($"Tel {written}."));
    }

    [Fact]
    public void AnotherPhoneStays()
    {
        Assert.Equal("[OWNER_FIRST_NAME], 01 99 00 12 34", _masker.Mask("Camille, 01 99 00 12 34"));
    }

    [Fact]
    public void TheFirstNameAloneIsReplacedAndComesBackAlone()
    {
        var masked = _masker.Mask("Bonjour CAMILLE,\nmerci Camille. Camillerie reste.");

        Assert.Equal("Bonjour [OWNER_FIRST_NAME],\nmerci [OWNER_FIRST_NAME]. Camillerie reste.", masked);
        Assert.Equal("Bonjour Camille,\nmerci Camille. Camillerie reste.", _masker.Unmask(masked));
    }

    [Fact]
    public void TheFamilyNameAloneIsReplacedAndComesBackAlone()
    {
        var masked = _masker.Mask("Madame MARTIN,\nLucie Martin est en copie. Martinez reste.");

        Assert.Equal("Madame [OWNER_FAMILY_NAME],\nLucie [OWNER_FAMILY_NAME] est en copie. Martinez reste.", masked);
        Assert.Equal("Madame Martin,\nLucie Martin est en copie. Martinez reste.", _masker.Unmask(masked));
    }

    [Fact]
    public void AFamilyNameOfSeveralWordsGoesAsOnePiece()
    {
        var masker = new Masker([("OWNER_NAME", "Camille de la Fontaine")]);

        var masked = masker.Mask("Bonjour Monsieur de la Fontaine, Camille");

        Assert.Equal("Bonjour Monsieur [OWNER_FAMILY_NAME], [OWNER_FIRST_NAME]", masked);
        Assert.Equal("Bonjour Monsieur de la Fontaine, Camille", masker.Unmask(masked));
    }

    [Fact]
    public void TheFullNameStillGoesAsOnePiece()
    {
        Assert.Equal("Bonjour [OWNER_NAME] et [OWNER_NAME]", _masker.Mask("Bonjour Camille Martin et Martin Camille"));
    }

    [Fact]
    public void TheLongestValueGoesFirst()
    {
        Assert.Equal("[OWNER_EMAIL]", _masker.Mask("camille.martin@example.org"));
    }

    [Fact]
    public void AnIbanIsReplaced()
    {
        Assert.Equal("Pay to [IBAN] now", _masker.Mask("Pay to FR76 3000 6000 0112 3456 7890 189 now"));
        Assert.Equal("[IBAN]", _masker.Mask("FR7630006000011234567890189"));
    }
}
