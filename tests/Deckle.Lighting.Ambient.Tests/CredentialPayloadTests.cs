using Deckle.TestSupport;
using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "regression")]
public sealed class CredentialPayloadTests
{
    private static readonly string[] CredentialShapedNames =
        ["username", "clientkey", "client_key", "application_key", "app_key"];

    [Fact]
    public void NoHueEventCarriesAPayloadNamedAfterACredential()
    {
        string[] offending = ProviderManifest.PayloadNamesOf(typeof(DeckleAmbientSource))
            .Where(name => !name.EndsWith("_present", StringComparison.Ordinal))
            .Where(name => CredentialShapedNames.Any(
                shape => name.Contains(shape, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        Assert.Empty(offending);
    }
}