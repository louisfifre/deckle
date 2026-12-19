using Deckle.Core;

namespace Deckle.Install;

public static class InstallPaths
{
    public static string DefaultInstallDir => Path.Combine(LocalAppData, "Programs", "Deckle");

    public static string DefaultProvidersDir => Path.Combine(LocalAppData, "Programs", "Deckle Providers");

    public static string LegacyAnytypeProviderDir => Path.Combine(DefaultInstallDir, "anytype");

    public static string[] ProviderDirectories =>
        [DefaultProvidersDir, LegacyAnytypeProviderDir];

    public static string DefaultDataDir => DefaultDataRoot.Resolve();

    private static string LocalAppData =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
}
