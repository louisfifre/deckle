using Xunit;

namespace Deckle.Browser.Tests;

// D7.1, the clause "never shows a user name or a password": what the address
// field shows of a page (SiteName.Display, and the "not secure" words' test)
// holds the registrable domain alone, whatever the address carries before the host.
// The credentials are the commit guard's standard example form, user:password.
[Trait("Category", "unit")]
public sealed class SiteNameCredentialsTests
{
    [Theory]
    [InlineData("https://user:password@example.com/a?b=c", "example.com")]
    [InlineData("http://user:password@mail.example.org:8080/", "example.org")]
    [InlineData("https://user@example.com/", "example.com")]
    [InlineData("https://:password@example.com/", "example.com")]
    public void AnAddressWithCredentialsShowsTheRegistrableDomainAlone(string address, string expected)
    {
        string shown = SiteName.Display(new Uri(address));

        Assert.Equal(expected, shown);
    }

    [Theory]
    [InlineData("https://user:password@example.com/", "user")]
    [InlineData("https://user:password@example.com/", "password")]
    [InlineData("https://user:password@example.com/", "@")]
    [InlineData("https://user:password@example.com/", ":")]
    public void NeitherANameNorAPasswordIsInWhatTheFieldShows(string address, string secret)
    {
        string shown = SiteName.Display(new Uri(address));

        Assert.DoesNotContain(secret, shown, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAddressWithCredentialsOverPlainHttpIsStillNotSecure()
    {
        Assert.True(SiteName.IsNotSecure(new Uri("http://user:password@example.com/")));
        Assert.False(SiteName.IsNotSecure(new Uri("https://user:password@example.com/")));
    }
}
