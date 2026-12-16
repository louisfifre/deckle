namespace Deckle.Projects;

internal static class PyProjectManifest
{
    public static string? Version(string text) =>
        TomlVersion.Read(text, "version", "project", "tool.poetry");
}
