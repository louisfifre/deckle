using System.Diagnostics;

namespace Deckle.Install;

public static class RunningProcesses
{
    public static string[] FromFolder(string folder, params string[] excludedFolders)
    {
        if (!Directory.Exists(folder)) return [];

        string[] exclusions = excludedFolders
            .Where(Directory.Exists)
            .Select(path => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar))
            .ToArray();

        var found = new List<string>();
        foreach (string exe in Directory.EnumerateFiles(folder, "*.exe", SearchOption.AllDirectories))
        {
            if (exclusions.Any(excluded => IsUnder(exe, excluded))) continue;
            string name = Path.GetFileNameWithoutExtension(exe);
            Process[] candidates = Process.GetProcessesByName(name);
            try
            {
                foreach (Process process in candidates)
                {
                    if (process.Id == Environment.ProcessId) continue;
                    if (SameFile(TryGetImagePath(process), exe)) { found.Add(name); break; }
                }
            }
            finally
            {
                foreach (Process process in candidates) process.Dispose();
            }
        }
        return found.ToArray();
    }

    public static string[] StopFromFolder(string folder)
    {
        if (!Directory.Exists(folder)) return [];

        var failures = new List<string>();
        foreach (string exe in Directory.EnumerateFiles(folder, "*.exe", SearchOption.AllDirectories))
        {
            string name = Path.GetFileNameWithoutExtension(exe);
            foreach (Process process in Process.GetProcessesByName(name))
            {
                try
                {
                    if (process.Id == Environment.ProcessId || !SameFile(TryGetImagePath(process), exe))
                        continue;

                    process.Kill(entireProcessTree: false);
                    if (!process.WaitForExit(milliseconds: 5_000))
                        failures.Add($"{name} (PID {process.Id}) did not stop");
                }
                catch (InvalidOperationException)
                {
                }
                catch (Exception ex)
                {
                    failures.Add($"{name} (PID {process.Id}): {ex.Message}");
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        return [.. failures.Distinct(StringComparer.Ordinal)];
    }

    private static string? TryGetImagePath(Process process)
    {
        try { return process.MainModule?.FileName; }
        catch { return null; }
    }

    private static bool SameFile(string? a, string b) =>
        a is not null && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    private static bool IsUnder(string path, string folder)
    {
        string full = Path.GetFullPath(path);
        string prefix = folder + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
