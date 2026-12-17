using System.Diagnostics;
using System.Reflection;

using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Install;
using Deckle.Modules;
using Deckle.Notifications;
using Deckle.Setup;

namespace Deckle.App;

public partial class App
{
    private Deckle.Setup.SetupWindow? _updateWindow;

    private CancellationTokenSource? _updateChecksCts;

    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(24);

    private void WireUpdaterHooks()
    {
        Settings.SettingsHost.GetAppVersion = CurrentDisplayVersion;
        Settings.SettingsHost.GetAppStage = CurrentStage;
        Settings.SettingsHost.GetAvailableUpdateVersion = () => UpdateService.Available?.Version;
        Settings.SettingsHost.StartUpdate = StartUpdateFlow;
    }

    private void StartUpdateChecks()
    {
        if (!UpdateService.IsInstalledLaunch()) return;

        var dq = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        var cts = new CancellationTokenSource();
        _updateChecksCts = cts;
        CancellationToken ct = cts.Token;
        DeckleAppSource.Log.UpdateChecksStarted((int)UpdateCheckInterval.TotalSeconds);
        _ = Task.Run(async () =>
        {
            var prompted = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                while (true)
                {
                    try
                    {
                        if (!Settings.SettingsService.Instance.Current.Updates.AutoCheckEnabled)
                        {
                            DeckleAppSource.Log.UpdateCheckOutcome("disabled", "", "", "");
                        }
                        else if (await UpdateService.CheckAsync().ConfigureAwait(false) is not { } update)
                        {
                            DeckleAppSource.Log.UpdateCheckOutcome("up_to_date", "", "", "");
                        }
                        else if (!prompted.Add(update.Version))
                        {
                            DeckleAppSource.Log.UpdateCheckOutcome("already_prompted", update.Version, "", "");
                        }
                        else
                        {
                            DeckleAppSource.Log.UpdateCheckOutcome("available", update.Version, "", "");
                            if (NotificationDispatcher.Instance is { } dispatcher)
                            {
                                var response = await dispatcher.PromptAsync(
                                    SetupNotifications.UpdateAvailable, new object?[] { update.Version })
                                    .ConfigureAwait(false);
                                if (SetupNotifications.ShouldOpenUpdateWindow(response))
                                    dq.TryEnqueue(StartUpdateFlow);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        DeckleAppSource.Log.UpdateCheckOutcome("failed", "", ExceptionTypeName.Of(ex), ex.Message);
                    }
                    await Task.Delay(UpdateCheckInterval, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                DeckleAppSource.Log.UpdateChecksStopped("shutdown");
            }
        });
    }

    private void StopUpdateChecks()
    {
        CancellationTokenSource? cts = _updateChecksCts;
        _updateChecksCts = null;
        cts?.Cancel();
    }

    private void StartUpdateFlow()
    {
        if (_updateWindow is not null)
        {
            _updateWindow.Activate();
            return;
        }
        if (UpdateService.Available is not { } update)
        {
            DeckleAppSource.Log.UpdateFlowRefused("no_pending_update");
            return;
        }
        if (UninstallEntry.Read() is not { } existing)
        {
            DeckleAppSource.Log.UpdateFlowRefused("install_not_registered");
            return;
        }

        var context = new SetupContext
        {
            UpdateMode       = true,
            PendingUpdate    = update,
            InstallDirectory = existing.InstallDir,
        };
        var setup = new Deckle.Setup.SetupWindow(context);
        _updateWindow = setup;
        setup.Body.Navigate(typeof(UpdateDownloadPage), setup);
        setup.Activate();
        DeckleAppSource.Log.UpdateFlowStarted(update.Version);
        _ = CompleteUpdateAsync(setup);
    }

    private async Task CompleteUpdateAsync(Deckle.Setup.SetupWindow setup)
    {
        var stopwatch = Stopwatch.StartNew();
        bool ok;
        try
        {
            ok = await setup.Completion;
        }
        catch (Exception ex)
        {
            _updateWindow = null;
            DeckleAppSource.Log.UpdateFlowFailed(ExceptionTypeName.Of(ex), ex.Message, stopwatch.ElapsedMilliseconds);
            return;
        }
        _updateWindow = null;
        DeckleAppSource.Log.UpdateFlowFinished(ok ? "completed" : "cancelled", stopwatch.ElapsedMilliseconds);
        if (ok) QuitApp();
    }

    private static string CurrentDisplayVersion() => Deckle.Hosting.ProcessVersion.Display();


    private static string CurrentStage()
    {
        return typeof(App).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(static a => a.Key == "Stage")?.Value ?? "";
    }

    private async Task RunUpdateApplyAsync(string[] args)
    {
        AppDiagnosticsBootstrap.InitializeLocalSinks(AppPaths.DiagnosticsDirectory);
        AppModules.RegisterAll();

        string? target  = ArgumentValue(args, "--target");
        string? cleanup = ArgumentValue(args, "--cleanup");
        int? predecessor = int.TryParse(
            ArgumentValue(args, "--wait-pid"),
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out int parsedPredecessor)
                ? parsedPredecessor
                : null;
        DeckleAppSource.Log.InstallModeEntered();
        DeckleAppSource.Log.InstallModeEnteredDetail(UpdateApplyMode, "", cleanup ?? "", "");

        if (target is null || !File.Exists(Path.Combine(target, "Deckle.exe")))
        {
            ReportTransactionalModeExit(
                UpdateApplyMode, "refused", target is null ? "target_missing" : "target_not_an_install");
            Environment.Exit(1);
        }

        string uninstaller = Path.Combine(target!, "Deckle-Installer.exe");

        var context = new SetupContext
        {
            InstallMode      = true,
            UpdateMode       = true,
            InstallDirectory = target!,
            DataDirectory    = UserEnvironment.GetDataRoot() ?? InstallPaths.DefaultDataDir,
            StubPath         = File.Exists(uninstaller) ? uninstaller : null,
            CleanupDirectory = cleanup,
            PredecessorProcessId = predecessor,
            SelectedModules  = ModulePresence.Choice
                ?? ModuleRegistry.Modules.Select(m => m.Id).ToHashSet(StringComparer.Ordinal),
        };

        var setup = new Deckle.Setup.SetupWindow(context);
        setup.Body.Navigate(typeof(DeployPage), setup);
        setup.Activate();

        bool ok = await setup.Completion;
        ReportTransactionalModeExit(UpdateApplyMode, ok ? "completed" : "cancelled", "none");
        Environment.Exit(0);
    }
}
