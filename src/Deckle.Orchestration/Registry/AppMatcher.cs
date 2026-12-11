namespace Deckle.Orchestration;

public static class AppMatcher
{
    public static string NormalizeProcessName(string? nameOrPath)
    {
        if (string.IsNullOrWhiteSpace(nameOrPath)) return string.Empty;

        string name = nameOrPath.Trim();
        int slash = name.LastIndexOfAny(['\\', '/']);
        if (slash >= 0) name = name[(slash + 1)..];
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        return name;
    }

    public static AppEntry? Match(
        IReadOnlyList<AppEntry> entries, string? processName, string? executablePath)
    {
        string? fullPath = TryFullPath(executablePath);

        if (fullPath is not null)
        {
            foreach (AppEntry entry in entries)
            {
                if (!entry.Enabled) continue;
                string? entryPath = TryFullPath(entry.ExecutablePath);
                if (entryPath is not null
                    && string.Equals(entryPath, fullPath, StringComparison.OrdinalIgnoreCase))
                    return entry;
            }

            foreach (AppEntry entry in entries)
            {
                if (!entry.Enabled) continue;
                if (IsUnder(fullPath, entry.InstallDirectory))
                    return entry;
            }
        }

        string name = NormalizeProcessName(processName ?? executablePath);
        if (name.Length == 0) return null;

        foreach (AppEntry entry in entries)
        {
            if (!entry.Enabled) continue;
            if (string.Equals(entry.ProcessName, name, StringComparison.OrdinalIgnoreCase)
                && NameTierAdmits(entry, fullPath))
                return entry;
        }
        return null;
    }

    private static bool NameTierAdmits(AppEntry entry, string? processPath)
    {
        if (processPath is null) return true;
        if (TryFullPath(entry.ExecutablePath) is null) return true;
        return IsUnder(processPath, entry.InstallDirectory);
    }

    public static bool IsDuplicate(IReadOnlyList<AppEntry> entries, AppEntry candidate)
    {
        string? path = TryFullPath(candidate.ExecutablePath);
        string? directory = TryFullDirectory(candidate.InstallDirectory);

        foreach (AppEntry entry in entries)
        {
            if (path is not null
                && string.Equals(TryFullPath(entry.ExecutablePath), path, StringComparison.OrdinalIgnoreCase))
                return true;
            if (directory is not null
                && string.Equals(TryFullDirectory(entry.InstallDirectory), directory, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static IReadOnlyList<AppEntry> SelectNew(
        IReadOnlyList<AppEntry> existing, IEnumerable<AppEntry> candidates)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(candidates);

        var seen = new List<AppEntry>(existing);
        var fresh = new List<AppEntry>();
        foreach (AppEntry candidate in candidates)
        {
            if (IsDuplicate(seen, candidate)) continue;
            seen.Add(candidate);
            fresh.Add(candidate);
        }
        return fresh;
    }

    private static bool IsUnder(string fullPath, string? directory)
    {
        string? root = TryFullDirectory(directory);
        if (root is null) return false;
        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryFullPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            return Path.GetFullPath(path.Trim());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static string? TryFullDirectory(string? directory)
    {
        string? full = TryFullPath(directory);
        if (full is null) return null;
        string trimmed = Path.TrimEndingDirectorySeparator(full);
        return trimmed.EndsWith(':') ? full : trimmed;
    }
}
