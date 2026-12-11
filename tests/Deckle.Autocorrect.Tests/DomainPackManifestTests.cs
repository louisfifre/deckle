using System.IO;
using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

public class DomainPackManifestTests
{
    private static string DataDirectory =>
        Path.Combine(AppContext.BaseDirectory, "Data");

    [Fact]
    [Trait("Category", "integration")]
    public void EveryShippedPackShipsItsManifest()
    {
        foreach (DomainPack pack in DomainPack.Shipped)
        {
            Assert.True(
                File.Exists(Path.Combine(DataDirectory, pack.ManifestFileName)),
                $"Pack '{pack.Id}' ships forms without a dilution manifest.");
        }
    }

    [Fact]
    [Trait("Category", "integration")]
    public void ManifestShippedFormsMatchesTheArtifact()
    {
        foreach (DomainPack pack in DomainPack.Shipped)
        {
            DomainPackManifest? manifest = DomainPackManifest.TryLoad(DataDirectory, pack);
            Assert.NotNull(manifest);

            FrequencyLexicon? forms = pack.TryLoad(DataDirectory);
            Assert.NotNull(forms);

            Assert.Equal(forms.Count, manifest.ShippedForms);
        }
    }

    [Fact]
    [Trait("Category", "integration")]
    public void ManifestIdentifiesThePackItShipsWith()
    {
        foreach (DomainPack pack in DomainPack.Shipped)
        {
            DomainPackManifest? manifest = DomainPackManifest.TryLoad(DataDirectory, pack);

            Assert.NotNull(manifest);
            Assert.Equal(pack.Id, manifest.Id);
        }
    }

    [Fact]
    [Trait("Category", "integration")]
    public void ShippedPacksHaveNoFormLeftPendingJudgment()
    {
        foreach (DomainPack pack in DomainPack.Shipped)
        {
            DomainPackManifest? manifest = DomainPackManifest.TryLoad(DataDirectory, pack);

            Assert.NotNull(manifest);
            Assert.Equal(0, manifest.PendingJudgment);
        }
    }

    [Fact]
    [Trait("Category", "integration")]
    public void TryLoad_ReturnsNullWhenNoManifestShips()
    {
        var absent = new DomainPack("fr-nothing", "computing", "fr");

        Assert.Null(DomainPackManifest.TryLoad(DataDirectory, absent));
    }
}
