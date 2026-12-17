using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Hosting;

public static class StagedUpdate
{
    public const string CurrentFolderName = "current";
    public const string NextFolderName = "next";
    public const string ApplyScriptName = "apply-update.ps1";

    public const string NoUpdateVariable = "DECKLE_PROD_NO_UPDATE";

    private const string NoteFileName = "staged-update.log";

    public static bool TryHandOff()
    {
        bool skip = Environment.GetEnvironmentVariable(NoUpdateVariable) is not null;
        Environment.SetEnvironmentVariable(NoUpdateVariable, null);
        if (skip) return false;

        string? exePath = Environment.ProcessPath;
        if (exePath is null) return false;
        string exeName = Path.GetFileName(exePath);
        if (FindPendingRoot(AppContext.BaseDirectory, exeName) is not { } root) return false;
        if (AnotherInstanceRuns(exePath)) return false;

        try
        {
            using Process helper = StartHelper(root, exeName, Environment.GetCommandLineArgs().Skip(1));
            Note(root, $"update handed off | helper_pid={helper.Id} | root={root}");
            return true;
        }
        catch (Exception ex)
        {
            Note(root, $"update hand-off failed | ex_type={ExceptionTypeName.Of(ex)} | ex_message={ex.Message} | outcome=runs_current");
            return false;
        }
    }

    public static string? FindPendingRoot(string baseDirectory, string exeName)
    {
        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDirectory));
        if (!string.Equals(Path.GetFileName(folder), CurrentFolderName, StringComparison.OrdinalIgnoreCase))
            return null;

        string? root = Path.GetDirectoryName(folder);
        if (root is null) return null;

        bool staged = File.Exists(Path.Combine(root, NextFolderName, exeName));
        bool helper = File.Exists(Path.Combine(root, ApplyScriptName));
        return staged && helper ? root : null;
    }

    public static Process StartHelper(string root, string exeName, IEnumerable<string> args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = root,
        };
        foreach (string arg in new[]
        {
            "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden",
            "-File", Path.Combine(root, ApplyScriptName), "-Root", root, "-Exe", exeName,
        })
            psi.ArgumentList.Add(arg);
        foreach (string arg in args) psi.ArgumentList.Add(arg);

        return Process.Start(psi) ?? throw new InvalidOperationException("Process.Start returned no process.");
    }

    private static bool AnotherInstanceRuns(string exePath)
    {
        int self = Environment.ProcessId;
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exePath)))
        {
            using (process)
            {
                if (process.Id == self) continue;
                string? path;
                try { path = process.MainModule?.FileName; }
                catch (Exception) { continue; }
                if (string.Equals(path, exePath, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }

    private static void Note(string root, string line)
        => NoteFile.Append(
            Path.Combine(root, NoteFileName),
            $"pid={Environment.ProcessId} | {line}",
            DateTimeOffset.Now);
}
