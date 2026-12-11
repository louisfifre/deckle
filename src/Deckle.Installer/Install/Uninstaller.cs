using System.Diagnostics;
using Deckle.Install;

namespace Deckle.Installer;

internal static class Uninstaller
{
    public static int Run(CliArgs cli)
    {
        string installDir = Path.GetDirectoryName(Environment.ProcessPath
            ?? throw new InvalidOperationException("cannot resolve the uninstaller's own path."))!;
        string? dataRoot = UserEnvironment.GetDataRoot();
        string dataDir = dataRoot ?? InstallPaths.DefaultDataDir;

        bool removeData = false;
        if (!cli.AssumeYes)
        {
            bool proceed = MessageDialog.Confirm(nint.Zero,
                $"Remove Deckle?\n\nThis deletes the app folder:\n{installDir}",
                "Uninstall Deckle");
            if (!proceed)
            {
                InstallLog.MarkCancelled();
                InstallLog.Info("Uninstall cancelled | reason=user_declined");
                return 0;
            }

            if (Directory.Exists(dataDir))
                removeData = MessageDialog.ConfirmDestructive(nint.Zero,
                    $"Also delete Deckle's data folder?\n\n{dataDir}\n\n" +
                    "This holds your settings and the downloaded speech models (several gigabytes). " +
                    "Choose No to keep them.",
                    "Delete data and models");
        }
        InstallLog.Info(
            $"Uninstall confirmed | install_dir={installDir} | data_dir={dataDir} | remove_data={removeData} | custom_data_root={dataRoot is not null}");

        string legacyProvidersDir = InstallPaths.LegacyAnytypeProviderDir;
        string[] running = RunningProcesses.FromFolder(installDir, legacyProvidersDir);
        if (running.Length > 0)
        {
            InstallLog.Error(
                $"Uninstall blocked | reason=app_running | count={running.Length} | processes={string.Join(",", running)}");
            MessageDialog.Error(nint.Zero,
                $"Deckle is still running ({string.Join(", ", running)}).\n\n" +
                "Close it, then run the uninstaller again.");
            return 1;
        }

        string[] providerRoots = [.. InstallPaths.ProviderDirectories
            .Distinct(StringComparer.OrdinalIgnoreCase)];
        string[] providerFailures = [.. providerRoots.SelectMany(root =>
            RunningProcesses.StopFromFolder(root).Select(failure => $"{root}: {failure}"))];
        if (providerFailures.Length > 0)
        {
            InstallLog.Error(
                $"Uninstall blocked | reason=provider_stop_failed | count={providerFailures.Length} | failures={InstallLog.Flatten(string.Join("; ", providerFailures))}");
            MessageDialog.Error(nint.Zero,
                "Deckle could not stop its provider processes:\n\n" +
                string.Join("\n", providerFailures) +
                "\n\nThe provider files were left in place.");
            return 1;
        }

        var window = new ProgressWindow("Uninstall Deckle");
        string? providerResidual = null;
        Task worker = Task.Run(() =>
        {
            try
            {
                try { window.ReportMarquee("Removing Deckle…"); }
                catch (Exception ex) { InstallLog.Verbose($"progress report failed | {InstallLog.Cause(ex)}"); }

                foreach (string root in providerRoots) TryDeleteTree(root);
                string[] residuals = providerRoots.Where(Directory.Exists).ToArray();
                if (residuals.Length > 0)
                {
                    InstallLog.Error(
                        $"Uninstall failed | reason=provider_folder_residual | count={residuals.Length} | folders={string.Join(",", residuals)}");
                    providerResidual = "Deckle's provider folders could not be removed:\n" +
                        string.Join("\n", residuals);
                    return;
                }

                try { Shortcut.RemoveStartMenu("Deckle"); }
                catch (Exception ex) { InstallLog.Warning($"Start Menu shortcut not removed | reason=remove_failed | {InstallLog.Cause(ex)}"); }
                try { UninstallEntry.Remove(); }
                catch (Exception ex) { InstallLog.Warning($"Installed-apps entry not removed | reason=remove_failed | {InstallLog.Cause(ex)}"); }

                if (removeData)
                {
                    try { FolderSafety.RemoveDataRoot(dataDir); }
                    catch (Exception ex) { InstallLog.Verbose($"data folder delete failed | path={dataDir} | {InstallLog.Cause(ex)}"); }
                    if (Directory.Exists(dataDir))
                        InstallLog.Warning($"Data folder not fully removed | reason=delete_failed | path={dataDir}");
                }
                if (dataRoot is not null)
                {
                    try { UserEnvironment.ClearDataRoot(); }
                    catch (Exception ex) { InstallLog.Warning($"Data root variable not cleared | reason=clear_failed | {InstallLog.Cause(ex)}"); }
                }
            }
            finally { window.RequestClose(); }
        });

        window.Show();
        window.RunMessageLoop();
        worker.GetAwaiter().GetResult();

        if (providerResidual is not null)
        {
            MessageDialog.Error(nint.Zero, providerResidual);
            return 1;
        }

        ScheduleFolderDeletion(installDir);
        return 0;
    }

    private static void ScheduleFolderDeletion(string installDir)
    {
        if (installDir.IndexOfAny(CmdMetacharacters) >= 0)
        {
            InstallLog.Warning(
                $"Install folder deleted in process | reason=path_has_cmd_metacharacters | path={installDir}");
            TryDeleteTree(installDir);
            return;
        }

        var psi = new ProcessStartInfo("cmd.exe",
            $"/c ping 127.0.0.1 -n 2 >nul & rmdir /s /q \"{installDir}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        using Process cleaner = Process.Start(psi)!;
        InstallLog.Info($"Install folder deletion scheduled | pid={cleaner.Id} | path={installDir}");
    }

    private static readonly char[] CmdMetacharacters = { '"', '&', '|', '<', '>', '^', '%' };

    private static void TryDeleteTree(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch (Exception ex) { InstallLog.Verbose($"folder delete failed | path={dir} | {InstallLog.Cause(ex)}"); }
    }
}
