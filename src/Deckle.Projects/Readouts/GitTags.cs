using System.Text.RegularExpressions;

namespace Deckle.Projects;

public static partial class GitTags
{
    public static string? Highest(IEnumerable<string> tags)
    {
        (long Major, long Minor, long Patch)? best = null;
        foreach (string tag in tags)
        {
            Match match = Release().Match(tag.Trim());
            if (!match.Success) continue;
            if (!long.TryParse(match.Groups[1].Value, out long major)
                || !long.TryParse(match.Groups[2].Value, out long minor)
                || !long.TryParse(match.Groups[3].Value, out long patch))
                continue;

            var candidate = (major, minor, patch);
            if (best is null || candidate.CompareTo(best.Value) > 0) best = candidate;
        }
        return best is { } v ? $"v{v.Major}.{v.Minor}.{v.Patch}" : null;
    }

    public static string WithoutV(string version) =>
        version.Length > 1 && (version[0] is 'v' or 'V') && char.IsAsciiDigit(version[1]) ? version[1..] : version;

    [GeneratedRegex(@"^[vV]?(\d+)\.(\d+)\.(\d+)$")]
    private static partial Regex Release();
}
