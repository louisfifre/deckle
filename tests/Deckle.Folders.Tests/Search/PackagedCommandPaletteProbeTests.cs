using Xunit;

namespace Deckle.Folders.Tests;

[Trait("Category", "integration")]
public sealed class PackagedCommandPaletteProbeTests
{
    [Fact]
    public void APackageEveryWindowsHasReadsAsInstalled()
    {
        var probe = new PackagedCommandPaletteProbe("Microsoft.Windows.ShellExperienceHost_cw5n1h2txyewy");

        Assert.True(probe.IsInstalled());
    }

    [Fact]
    public void APackageNoMachineHasReadsAsAbsent()
    {
        var probe = new PackagedCommandPaletteProbe("Deckle.NoSuchPackage_0000000000000");

        Assert.False(probe.IsInstalled());
    }
}
