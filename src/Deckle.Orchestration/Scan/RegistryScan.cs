using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public sealed record ScanResult(int SteamFound, int FolderFound, int Added);

public static class RegistryScan
{
    public static ScanResult Run(OrchestrationSettingsService service)
    {
        ArgumentNullException.ThrowIfNull(service);

        IReadOnlyList<string> scanFolders = service.Current.ScanFolders;
        DeckleOrchestrationSource.Log.ScanStarted(scanFolders.Count);
        try
        {
            string? steamRoot = SteamLibrary.LocateSteamRoot();
            if (steamRoot is null) DeckleOrchestrationSource.Log.SteamNotFound();

            IReadOnlyList<AppEntry> steam = CollectSteam(steamRoot);
            IReadOnlyList<AppEntry> folders = CollectFolders(scanFolders);
            int added = service.AddEntriesIfNew([.. steam, .. folders]);

            DeckleOrchestrationSource.Log.ScanCompleted();
            DeckleOrchestrationSource.Log.ScanCompletedDetail(steam.Count, folders.Count, added);
            return new ScanResult(steam.Count, folders.Count, added);
        }
        catch (Exception ex)
        {
            DeckleOrchestrationSource.Log.ScanFailed(ExceptionTypeName.Of(ex), ex.Message);
            throw;
        }
    }

    internal static IReadOnlyList<AppEntry> CollectSteam(string? steamRoot)
    {
        if (steamRoot is null) return [];

        var entries = new List<AppEntry>();
        foreach (SteamManifest manifest in SteamLibrary.ScanLibraries(SteamLibrary.LibraryRootsOf(steamRoot)))
        {
            string? exe = ExecutableLocator.Locate(manifest.InstallDirectory, [manifest.Name, manifest.InstallDir]);
            entries.Add(new AppEntry
            {
                DisplayName = manifest.Name,
                Kind = AppKind.Game,
                Source = AppSource.Steam,
                SteamAppId = manifest.AppId,
                InstallDirectory = manifest.InstallDirectory,
                ExecutablePath = exe,
                ProcessName = exe is null ? string.Empty : AppMatcher.NormalizeProcessName(exe),
            });
        }
        return entries;
    }

    internal static IReadOnlyList<AppEntry> CollectFolders(IEnumerable<string> folders)
    {
        var entries = new List<AppEntry>();
        foreach (string folder in folders)
        {
            if (!Directory.Exists(folder))
            {
                DeckleOrchestrationSource.Log.ScanFolderMissing(folder);
                continue;
            }
            entries.AddRange(FolderScanner.Scan(folder));
        }
        return entries;
    }
}
