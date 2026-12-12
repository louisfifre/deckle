using Xunit;

namespace Deckle.Browser.Tests;

// D7.5, "for one site": a grant of the five kinds holds for the origin it was
// given to, not for another scheme, port, subdomain or host of the same name.
[Trait("Category", "unit")]
public sealed class SitePermissionsGateTests
{
    private static readonly PermissionKind[] TheFive =
    [
        PermissionKind.Camera, PermissionKind.Microphone, PermissionKind.Geolocation,
        PermissionKind.Notifications, PermissionKind.ClipboardRead,
    ];

    [Theory]
    [InlineData("https://other.example")]
    [InlineData("https://sub.example.com")]
    [InlineData("http://example.com")]
    [InlineData("https://example.com:8443")]
    public void AGrantHoldsForItsSiteOnly(string otherSite)
    {
        var store = new SitePermissions();
        foreach (PermissionKind kind in TheFive) store.Set("https://example.com", kind, PermissionDecision.Allow);

        foreach (PermissionKind kind in TheFive)
        {
            Assert.Equal(PermissionDecision.Allow, store.Get("https://example.com", kind));
            Assert.Null(store.Get(otherSite, kind));
        }
    }
}
