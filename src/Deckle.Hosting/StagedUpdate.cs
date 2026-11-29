using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Hosting;

// Every app of the suite updates the way the prod copy of Deckle does
// (src/Deckle.App/ProdUpdate.cs says why this layout): scripts/deploy-prod.ps1
// writes a complete build into next\ beside the current\ folder the app runs
// from, and the next start of current\<app>.exe hands off to apply-update.ps1,
// which swaps the folders once no process of current\ runs and starts the new
// build. The Start menu shortcut points at current\<app>.exe, a path that
// never changes.
//
// A small app differs from Deckle on one point: started again while it runs,
// it hands its activation to the instance already open (ResidentInstance), so
// it never hands off while another instance runs from current\. The helper
// would wait for an app the person is using, then start nothing; the update
// waits for the start that follows the app's close instead.
public static class StagedUpdate
{
    public const string CurrentFolderName = "current";
    public const string NextFolderName = "next";
    public const string ApplyScriptName = "apply-update.ps1";

    // Set by the helper on the start that follows a failed swap, so that start
    // runs the build in place instead of handing off again in a loop. Removed
    // at once, so the next start retries the swap.
    public const string NoUpdateVariable = "DECKLE_PROD_NO_UPDATE";

    private const string NoteFileName = "staged-update.log";

    // The entry of a small app: true when the helper took over and Main must
    // return. It reads nothing of AppPaths, which creates the data root, so it
    // runs before the data migrations a Main starts with; the self-check never
    // hands off, since it runs from a build output and never from current\.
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
            // The staged build stays where it is and the next start tries
            // again; this one runs the build already in place.
            Note(root, $"update hand-off failed | ex_type={ex.GetType().Name} | ex_message={ex.Message} | outcome=runs_current");
            return false;
        }
    }

    // The root of an installed copy when baseDirectory is its current\ folder
    // and a staged build of exeName waits in next\ with the helper beside it;
    // null otherwise, which is every checkout, worktree and build output.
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

    // Starts the helper under Windows PowerShell, which ships with every
    // Windows 11; PowerShell 7 is a developer install an installed copy does
    // not require. The helper hands the arguments on to the new build.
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
                catch (Exception) { continue; } // exited, or another user's
                if (string.Equals(path, exePath, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }

    // The diagnostics stack does not exist yet, and the data root must not be
    // created before a migration: the line goes to the copy's root, beside the
    // helper's own apply-update.log.
    private static void Note(string root, string line)
        => NoteFile.Append(
            Path.Combine(root, NoteFileName),
            $"pid={Environment.ProcessId} | {line}",
            DateTimeOffset.Now);
}
