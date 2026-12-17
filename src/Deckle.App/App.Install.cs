using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Install;
using Deckle.Localization;
using Deckle.Modules;
using Deckle.Setup;

namespace Deckle.App;

public partial class App
{
    internal static readonly string[] TransactionalModeFlags =
        { "--install", "--install-continue", "--update-apply", "--relocate-data" };

    internal static bool IsTransactionalMode(string[] args)
        => Array.Exists(args, a => Array.IndexOf(TransactionalModeFlags, a) >= 0);

    private const string WizardMode       = "wizard";
    private const string ContinuationMode = "continuation";
    private const string UpdateApplyMode  = "update-apply";
    private const string RelocationMode   = "relocate";

    private static long _transactionalModeStarted;

    private bool TryEnterInstallMode()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "--install") >= 0)
        {
            _ = RunTransactionalModeAsync(WizardMode, () => RunInstallWizardAsync(args));
            return true;
        }
        if (Array.IndexOf(args, "--install-continue") >= 0)
        {
            _ = RunTransactionalModeAsync(ContinuationMode, () => RunInstallContinuationAsync(args));
            return true;
        }
        if (Array.IndexOf(args, "--update-apply") >= 0)
        {
            _ = RunTransactionalModeAsync(UpdateApplyMode, () => RunUpdateApplyAsync(args));
            return true;
        }
        if (Array.IndexOf(args, "--relocate-data") >= 0)
        {
            _ = RunTransactionalModeAsync(RelocationMode, () => RunDataRelocationAsync(args));
            return true;
        }
        return false;
    }

    private static async Task RunTransactionalModeAsync(string mode, Func<Task> run)
    {
        _transactionalModeStarted = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            await run();
        }
        catch (Exception ex)
        {
            DeckleAppSource.Log.TransactionalModeFailed(
                mode, ExceptionTypeName.Of(ex), ex.Message, TransactionalModeElapsedMs());
            DeckleAppSource.Log.CrashStackTrace(ex.ToString());
            Environment.Exit(1);
        }
    }

    private static long TransactionalModeElapsedMs()
        => (long)System.Diagnostics.Stopwatch.GetElapsedTime(_transactionalModeStarted).TotalMilliseconds;

    private static void ReportTransactionalModeExit(string mode, string outcome, string reason)
        => DeckleAppSource.Log.TransactionalModeExited(mode, outcome, reason, TransactionalModeElapsedMs());

    private async Task RunInstallWizardAsync(string[] args)
    {
        AppDiagnosticsBootstrap.InitializeLocalSinks(AppPaths.DiagnosticsDirectory);
        AppModules.RegisterAll();

        string? stub    = ArgumentValue(args, "--stub");
        string? cleanup = ArgumentValue(args, "--cleanup");
        DeckleAppSource.Log.InstallModeEntered();
        DeckleAppSource.Log.InstallModeEnteredDetail(WizardMode, stub ?? "", cleanup ?? "", "");

        UninstallEntry.ExistingInstall? existing = UninstallEntry.Read();
        string installDir = existing is not null && Directory.Exists(existing.InstallDir)
            ? existing.InstallDir
            : InstallPaths.DefaultInstallDir;

        var context = new SetupContext
        {
            InstallMode      = true,
            StubPath         = stub,
            CleanupDirectory = cleanup,
            InstallDirectory = installDir,
            DataDirectory    = UserEnvironment.GetDataRoot() ?? InstallPaths.DefaultDataDir,
            SelectedModules  = ModulePresence.Choice
                ?? (existing is null
                    ? ModulePresence.DefaultChoice()
                    : ModuleRegistry.Modules.Select(m => m.Id).ToHashSet(StringComparer.Ordinal)),
        };

        var setup = new SetupWindow(context);
        setup.Body.Navigate(typeof(ModulesPage), setup);
        setup.Activate();

        bool ok = await setup.Completion;
        ReportTransactionalModeExit(WizardMode, ok ? "completed" : "cancelled", "none");
        Environment.Exit(0);
    }

    private async Task RunInstallContinuationAsync(string[] args)
    {
        AppDiagnosticsBootstrap.InitializeLocalSinks(AppPaths.DiagnosticsDirectory);
        AppModules.RegisterAll();

        string? cleanup = ArgumentValue(args, "--cleanup");
        bool afterUpdate = Array.IndexOf(args, "--after-update") >= 0;
        DeckleAppSource.Log.InstallModeEntered();
        DeckleAppSource.Log.InstallModeEnteredDetail(ContinuationMode, "", cleanup ?? "", "");

        var context = new SetupContext
        {
            UpdateMode     = afterUpdate,
            ResumesInstall = !afterUpdate,
            SelectedModules = ModulePresence.Choice
                ?? ModuleRegistry.Modules.Select(m => m.Id).ToHashSet(StringComparer.Ordinal),
        };

        bool ok = true;
        bool pendingWork = InstallPlan.HasPendingWork(context);
        if (pendingWork)
        {
            if (afterUpdate && InstallPlan.IsParakeetModelPending(context))
                context.RepairNotice = Loc.Get("Setup_Repair_Missing");

            var setup = new SetupWindow(context);
            setup.Body.Navigate(typeof(InstallingPage), setup);
            setup.Activate();
            ok = await setup.Completion;
        }

        if (cleanup is not null)
        {
            try { Directory.Delete(cleanup, recursive: true); }
            catch (Exception ex)
            {
                DeckleAppSource.Log.InstallTempCleanupFailed(cleanup, ExceptionTypeName.Of(ex), ex.Message);
            }
        }

        ReportTransactionalModeExit(
            ContinuationMode,
            ok ? "completed" : "cancelled",
            pendingWork ? "none" : "nothing_to_provision");
        if (ok || afterUpdate) RestartViaShellExecute();
        Environment.Exit(0);
    }

    private static string? ArgumentValue(string[] args, string flag)
    {
        int idx = Array.IndexOf(args, flag);
        return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
    }
}
