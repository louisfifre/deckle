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
    public void AnotherPhoneAndTheFirstNameAloneStay()
    {
        Assert.Equal("Camille, 01 99 00 12 34", _masker.Mask("Camille, 01 99 00 12 34"));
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
