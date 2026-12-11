namespace Deckle.Projects;

internal static class VersionText
{
    public static string? Plain(string? value)
    {
        if (value is null) return null;
        string trimmed = value.Trim();
        if (trimmed.Length == 0) return null;
        if (trimmed.Contains('$') || trimmed.Contains('@') || trimmed.Contains('{')) return null;
        return trimmed;
    }
}
