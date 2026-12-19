using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public static class FolderScanner
{
    public static IReadOnlyList<AppEntry> Scan(string folder)
    {
        var entries = new List<AppEntry>();
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return entries;

        foreach (string subfolder in Enumerate(() => Directory.GetDirectories(folder), folder))
        {
            string name = Path.GetFileName(subfolder);
            string? exe = ExecutableLocator.Locate(subfolder, [name]);
            if (exe is null) continue;

            entries.Add(new AppEntry
            {
                DisplayName = name,
                Kind = AppKind.Game,
                Source = AppSource.Folder,
                InstallDirectory = subfolder,
                ExecutablePath = exe,
                ProcessName = AppMatcher.NormalizeProcessName(exe),
            });
        }

        foreach (string exe in Enumerate(() => Directory.GetFiles(folder, "*.exe"), folder))
        {
            string stem = AppMatcher.NormalizeProcessName(exe);
            if (ExecutableLocator.IsExcluded(stem)) continue;

            entries.Add(new AppEntry
            {
                DisplayName = AppDisplayName.Humanize(stem),
                Kind = AppKind.App,
                Source = AppSource.Folder,
                ExecutablePath = exe,
                ProcessName = stem,
            });
        }

        return entries;
    }

    private static string[] Enumerate(Func<string[]> list, string folder)
    {
        try
        {
            string[] items = list();
            Array.Sort(items, StringComparer.OrdinalIgnoreCase);
            return items;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleOrchestrationSource.Log.ScanPathSkipped(folder, ExceptionTypeName.Of(ex), ex.Message);
            return [];
        }
    }
}
