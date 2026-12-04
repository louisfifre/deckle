using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class PinnedCloseTests
{
    [Fact]
    public void BrowsedAwayGoesBackToThePinnedAddress()
    {
        Assert.Equal(PinnedCloseAction.GoToPinnedAddress,
            PinnedClose.Decide("https://a.test/other", "https://a.test/"));
    }

    [Fact]
    public void AtThePinnedAddressCloses()
    {
        Assert.Equal(PinnedCloseAction.Close, PinnedClose.Decide("https://a.test/", "https://a.test/"));
    }

    [Theory]
    [InlineData("https://a.test/#section", "https://a.test/")]
    [InlineData("https://a.test/", "https://a.test/#top")]
    [InlineData("https://a.test/#one", "https://a.test/#two")]
    public void AFragmentOnlyDifferenceCloses(string current, string pinned)
    {
        Assert.Equal(PinnedCloseAction.Close, PinnedClose.Decide(current, pinned));
    }

    [Fact]
    public void ADifferentQueryGoesBackToThePinnedAddress()
    {
        Assert.Equal(PinnedCloseAction.GoToPinnedAddress,
            PinnedClose.Decide("https://a.test/?q=1", "https://a.test/"));
    }
}
