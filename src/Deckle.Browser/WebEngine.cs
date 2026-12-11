namespace Deckle.Browser;

public static class WebEngine
{
    public const int MinimumMajor = 140;

    public static bool IsOutOfDate(string? versionString) =>
        Major(versionString) is { } major && major < MinimumMajor;

    public static int? Major(string? versionString)
    {
        if (string.IsNullOrWhiteSpace(versionString)) return null;
        string first = versionString.Trim().Split('.')[0];
        return int.TryParse(first, out int major) && major >= 0 ? major : null;
    }
}
