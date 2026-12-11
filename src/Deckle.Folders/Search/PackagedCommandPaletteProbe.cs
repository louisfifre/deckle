using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace Deckle.Folders;

public sealed class PackagedCommandPaletteProbe : ICommandPaletteProbe
{
    internal const string CommandPaletteFamily = "Microsoft.CommandPalette_8wekyb3d8bbwe";

    private readonly string _family;

    public PackagedCommandPaletteProbe() : this(CommandPaletteFamily) { }

    internal PackagedCommandPaletteProbe(string family) => _family = family;

    public bool IsInstalled() =>
        new PackageManager().FindPackagesForUser(string.Empty, _family).Any(IsUsable);

    private static bool IsUsable(Package package) => package.Status.VerifyIsOK();
}
