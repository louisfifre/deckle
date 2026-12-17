using Deckle.Diagnostics;
using Microsoft.Win32;

namespace Deckle.Orchestration;

public static class SteamLibrary
{
    // "Steamworks Common Redistributables" is a runtime package every Steam install carries, not a game.
    private const string RedistributablesAppId = "228980";

    public static string? LocateSteamRoot()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is string value && TryNormalizeRoot(value) is { } root)
                return root;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            DeckleOrchestrationSource.Log.SteamPathUnreadable("registry", ExceptionTypeName.Of(ex), ex.Message);
        }

        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (string.IsNullOrEmpty(programFiles)) return null;
        string fallback = Path.Combine(programFiles, "Steam");
        return Directory.Exists(fallback) ? fallback : null;
    }

    public static IReadOnlyList<string> ReadLibraryPaths(string libraryFoldersVdfText)
    {
        IReadOnlyList<KeyValuesNode> nodes = KeyValuesReader.Parse(libraryFoldersVdfText);
        KeyValuesNode? root = nodes.FirstOrDefault(
            n => string.Equals(n.Key, "libraryfolders", StringComparison.OrdinalIgnoreCase));
        if (root is null) return [];

        var paths = new List<string>();
        foreach (KeyValuesNode child in root.Children)
        {
            if (!IsNumbered(child.Key)) continue;
            string? path = child.Value ?? child.GetValue("path");
            if (string.IsNullOrWhiteSpace(path)) continue;
            if (paths.Exists(p => SamePath(p, path))) continue;
            paths.Add(path);
        }
        return paths;
    }

    public static SteamManifest? ReadManifest(string acfText, string libraryRoot)
    {
        IReadOnlyList<KeyValuesNode> nodes = KeyValuesReader.Parse(acfText);
        KeyValuesNode? state = nodes.FirstOrDefault(
            n => string.Equals(n.Key, "AppState", StringComparison.OrdinalIgnoreCase));
        if (state is null) return null;

        string? appId = state.GetValue("appid");
        string? name = state.GetValue("name");
        string? installDir = state.GetValue("installdir");
        if (string.IsNullOrWhiteSpace(appId)
            || string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(installDir))
            return null;

        string directory = Path.Combine(libraryRoot, "steamapps", "common", installDir);
        return new SteamManifest(appId, name, installDir, directory);
    }

    public static IReadOnlyList<SteamManifest> ScanLibraries(IEnumerable<string> libraryRoots)
    {
        ArgumentNullException.ThrowIfNull(libraryRoots);
        var manifests = new List<SteamManifest>();
        foreach (string root in libraryRoots)
        {
            if (!Path.IsPathFullyQualified(root)) continue;
            string steamapps = Path.Combine(root, "steamapps");
            if (!Directory.Exists(steamapps))
            {
                DeckleOrchestrationSource.Log.ScanFolderMissing(steamapps);
                continue;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(steamapps, "appmanifest_*.acf", SearchOption.TopDirectoryOnly);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogUnreadable(steamapps, ex);
                continue;
            }

            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            int kept = 0;
            int skipped = 0;
            foreach (string file in files)
            {
                SteamManifest? manifest;
                try
                {
                    manifest = ReadManifest(File.ReadAllText(file), root);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
                {
                    LogUnreadable(file, ex);
                    skipped++;
                    continue;
                }

                if (manifest is null
                    || manifest.AppId == RedistributablesAppId
                    || !Directory.Exists(manifest.InstallDirectory))
                {
                    skipped++;
                    continue;
                }
                manifests.Add(manifest);
                kept++;
            }

            DeckleOrchestrationSource.Log.SteamLibraryScanned(root, kept, skipped);
        }
        return manifests;
    }

    internal static IReadOnlyList<string> LibraryRootsOf(string steamRoot)
    {
        var roots = new List<string> { steamRoot };
        string vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(vdf)) return roots;

        try
        {
            foreach (string path in ReadLibraryPaths(File.ReadAllText(vdf)))
                if (!roots.Exists(r => SamePath(r, path))) roots.Add(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            LogUnreadable(vdf, ex);
        }
        return roots;
    }

    private static string? TryNormalizeRoot(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string path = value.Trim().Replace('/', Path.DirectorySeparatorChar);
        if (!Path.IsPathFullyQualified(path)) return null;
        try
        {
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            DeckleOrchestrationSource.Log.SteamPathUnreadable("registry_value", ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
        return Directory.Exists(path) ? path : null;
    }

    private static bool IsNumbered(string key) => key.Length > 0 && key.All(char.IsAsciiDigit);

    private static bool SamePath(string a, string b) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(a.Replace('/', '\\')),
            Path.TrimEndingDirectorySeparator(b.Replace('/', '\\')),
            StringComparison.OrdinalIgnoreCase);

    private static void LogUnreadable(string path, Exception ex) =>
        DeckleOrchestrationSource.Log.ScanPathSkipped(path, ExceptionTypeName.Of(ex), ex.Message);
}
