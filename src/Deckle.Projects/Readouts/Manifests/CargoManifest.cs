namespace Deckle.Projects;

internal static class CargoManifest
{
    public static string? Version(string text) =>
        TomlVersion.Read(text, "version", "package", "workspace.package");
}
