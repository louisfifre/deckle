namespace Deckle.Install;

public static class FolderSafety
{
    public const string OwnFolderName = "Deckle";

    public static string OwnFolderUnder(string picked)
    {
        string full = Path.GetFullPath(picked).TrimEnd('\\', '/');
        if (full.Length == 0) full = Path.GetFullPath(picked);
        return string.Equals(Path.GetFileName(full), OwnFolderName, StringComparison.OrdinalIgnoreCase)
            ? full
            : Path.Combine(full, OwnFolderName);
    }

    public static bool CanWrite(string folder)
    {
        string probe = Path.Combine(folder, $".deckle-write-test-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }

    private static readonly string[] OwnedFolders =
        ["backups", "recovery", "telemetry", "diagnostics", "models", "modules", "apps"];
    private static readonly string[] OwnedFilePrefixes =
        ["settings.json", "secrets.dat", "window-placement.json"];

    public static bool RemoveDataRoot(string root)
    {
        if (!Directory.Exists(root)) return true;

        string full = Path.GetFullPath(root).TrimEnd('\\', '/');
        if (string.Equals(Path.GetFileName(full), OwnFolderName, StringComparison.OrdinalIgnoreCase))
        {
            Directory.Delete(root, recursive: true);
            return true;
        }

        foreach (string entry in Directory.EnumerateFileSystemEntries(root))
        {
            string name = Path.GetFileName(entry);
            if (Directory.Exists(entry))
            {
                if (OwnedFolders.Contains(name, StringComparer.OrdinalIgnoreCase))
                    Directory.Delete(entry, recursive: true);
            }
            else if (OwnedFilePrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            {
                File.Delete(entry);
            }
        }

        if (Directory.EnumerateFileSystemEntries(root).Any()) return false;
        Directory.Delete(root);
        return true;
    }
}
