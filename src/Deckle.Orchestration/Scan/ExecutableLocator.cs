using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public static class ExecutableLocator
{
    private static readonly string[] ExcludedPatterns =
    [
        "unins*", "*setup*", "*install*", "*redist*", "vcredist*", "dxsetup*",
        "*crashhandler*", "*crashreport*",
    ];

    public static string? Locate(string installDirectory, IEnumerable<string> preferredStems)
    {
        ArgumentNullException.ThrowIfNull(preferredStems);
        if (!Directory.Exists(installDirectory)) return null;

        var candidates = new List<(string Path, long Size)>();
        AddExecutables(installDirectory, candidates);
        foreach (string subfolder in SafeSubdirectories(installDirectory))
            AddExecutables(subfolder, candidates);

        return Pick(candidates, preferredStems);
    }

    public static string? Pick(
        IReadOnlyList<(string Path, long Size)> candidates, IEnumerable<string> preferredStems)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(preferredStems);

        var kept = candidates
            .Where(c => !IsExcluded(Path.GetFileNameWithoutExtension(c.Path)))
            .ToList();
        if (kept.Count == 0) return null;

        string[] preferred = preferredStems
            .Select(Reduce)
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var exact = kept.Where(c => preferred.Contains(ReducedStem(c.Path))).ToList();
        if (exact.Count > 0) return Largest(exact);

        var prefix = kept.Where(c => preferred.Any(p => ReducedStem(c.Path).StartsWith(p, StringComparison.Ordinal))).ToList();
        if (prefix.Count > 0) return Largest(prefix);

        return Largest(kept);
    }

    public static bool IsExcluded(string stem) =>
        ExcludedPatterns.Any(pattern => WildcardMatch(stem, pattern));

    internal static string Reduce(string? text) =>
        string.IsNullOrEmpty(text)
            ? string.Empty
            : new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string ReducedStem(string path) => Reduce(Path.GetFileNameWithoutExtension(path));

    private static string Largest(List<(string Path, long Size)> candidates)
    {
        var best = candidates[0];
        foreach (var candidate in candidates)
            if (candidate.Size > best.Size) best = candidate;
        return best.Path;
    }

    private static bool WildcardMatch(string text, string pattern)
    {
        if (pattern.Length == 0) return text.Length == 0;
        if (pattern[0] == '*')
        {
            for (int i = 0; i <= text.Length; i++)
                if (WildcardMatch(text[i..], pattern[1..])) return true;
            return false;
        }
        return text.Length > 0
            && char.ToLowerInvariant(text[0]) == char.ToLowerInvariant(pattern[0])
            && WildcardMatch(text[1..], pattern[1..]);
    }

    private static void AddExecutables(string directory, List<(string Path, long Size)> candidates)
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(directory, "*.exe", SearchOption.TopDirectoryOnly))
                candidates.Add((file, new FileInfo(file).Length));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleOrchestrationSource.Log.ScanPathSkipped(directory, ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private static IEnumerable<string> SafeSubdirectories(string directory)
    {
        try
        {
            return Directory.GetDirectories(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleOrchestrationSource.Log.ScanPathSkipped(directory, ExceptionTypeName.Of(ex), ex.Message);
            return [];
        }
    }
}
