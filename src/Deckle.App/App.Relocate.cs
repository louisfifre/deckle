using System.Diagnostics;

using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Setup;

namespace Deckle.App;

public partial class App
{
    private void StartDataRelocation(string target)
    {
        string exe = Environment.ProcessPath!;
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute  = false,
            WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
        };
        psi.ArgumentList.Add("--relocate-data");
        psi.ArgumentList.Add("--to");
        psi.ArgumentList.Add(target);
        Process.Start(psi);
        QuitApp();
    }

    private async Task RunDataRelocationAsync(string[] args)
    {
        AppDiagnosticsBootstrap.InitializeLocalSinks(AppPaths.DiagnosticsDirectory);

        string? target = ArgumentValue(args, "--to");
        DeckleAppSource.Log.InstallModeEntered();
        DeckleAppSource.Log.InstallModeEnteredDetail(RelocationMode, "", "", "");

        if (!IsValidRelocationTarget(target))
        {
            ReportTransactionalModeExit(RelocationMode, "refused", "invalid_target");
            RestartViaShellExecute();
            return;
        }

        var context = new SetupContext
        {
            RelocateMode  = true,
            DataDirectory = target!,
        };
        var setup = new Deckle.Setup.SetupWindow(context);
        setup.Body.Navigate(typeof(RelocatePage), setup);
        setup.Activate();

        bool ok = await setup.Completion;
        ReportTransactionalModeExit(RelocationMode, ok ? "completed" : "cancelled", "none");
        if (!ok) RestartViaShellExecute();
        Environment.Exit(0);
    }

    private static bool IsValidRelocationTarget(string? target)
    {
        if (string.IsNullOrWhiteSpace(target) || !Path.IsPathRooted(target)) return false;

        string source = Path.GetFullPath(AppPaths.UserDataRoot).TrimEnd('\\');
        string full   = Path.GetFullPath(target).TrimEnd('\\');

        if (string.Equals(full, source, StringComparison.OrdinalIgnoreCase)) return false;
        if (full.StartsWith(source + "\\", StringComparison.OrdinalIgnoreCase)) return false;
        if (source.StartsWith(full + "\\", StringComparison.OrdinalIgnoreCase)) return false;
        if (Directory.Exists(full) && Directory.EnumerateFileSystemEntries(full).Any()) return false;

        return true;
    }

    private static void HandleDataRootCleanup(string[] cliArgs)
    {
        int idx = Array.IndexOf(cliArgs, "--cleanup-data");
        if (idx < 0 || idx + 1 >= cliArgs.Length) return;
        string oldRoot = cliArgs[idx + 1];

        _ = Task.Run(() =>
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                string old     = Path.GetFullPath(oldRoot).TrimEnd('\\');
                string current = Path.GetFullPath(AppPaths.UserDataRoot).TrimEnd('\\');
                string? skip =
                    string.Equals(old, current, StringComparison.OrdinalIgnoreCase) ? "is_live_root"
                    : !Directory.Exists(old) ? "not_found"
                    : !File.Exists(Path.Combine(old, "settings.json"))
                      && !Directory.Exists(Path.Combine(old, "modules")) ? "not_a_data_root"
                    : null;
                if (skip is not null)
                {
                    DeckleAppSource.Log.DataRootCleanupFinished("skipped", skip, stopwatch.ElapsedMilliseconds);
                    return;
                }

                DeckleAppSource.Log.DataRootCleanupStarting(old);
                Deckle.Install.FolderSafety.RemoveDataRoot(old);
                DeckleAppSource.Log.DataRootCleanupFinished("completed", "none", stopwatch.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                DeckleAppSource.Log.DataRootCleanupFailed(ExceptionTypeName.Of(ex), ex.Message, stopwatch.ElapsedMilliseconds);
            }
        });
    }
}
