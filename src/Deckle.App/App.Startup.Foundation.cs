using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Diagnostics.Telemetry;
using Deckle.Hud;
using Deckle.Lighting.Ambient;
using Deckle.Modules;
using Deckle.Setup;
using Deckle.Shell;
using Deckle.Shell.TaskbarCover;
using Deckle.Shell.TrayMenu;
using Deckle.Transcription;

namespace Deckle.App;

public partial class App
{
    private sealed class StartupContext
    {
        private readonly System.Diagnostics.Stopwatch? _stopwatch;
        private readonly List<string>? _milestones;

        internal StartupContext()
        {
            TraceEnabled = DeckleAppSource.Log.IsEnabled(
                System.Diagnostics.Tracing.EventLevel.Verbose,
                (System.Diagnostics.Tracing.EventKeywords)Keywords.Lifecycle);
            _stopwatch = TraceEnabled ? System.Diagnostics.Stopwatch.StartNew() : null;
            _milestones = TraceEnabled ? [] : null;
        }

        internal bool TraceEnabled { get; }
        internal bool TranscriptionPresent { get; set; }
        internal bool RewritePresent { get; set; }
        internal bool AutocorrectPresent { get; set; }
        internal bool AmbientPresent { get; set; }
        internal bool TrackpadPresent { get; set; }
        internal bool PrecisionScrollPresent { get; set; }
        internal bool OrchestrationPresent { get; set; }
        internal bool AnytypePresent { get; set; }

        internal void Milestone(string name)
        {
            if (TraceEnabled)
                _milestones!.Add($"{name} +{_stopwatch!.ElapsedMilliseconds}ms");
        }

        internal void Compose(string module, Action compose)
        {
            DeckleAppSource.Log.ModuleStarting(module);
            try
            {
                compose();
            }
            catch (Exception ex)
            {
                DeckleAppSource.Log.ModuleFailed(module, ExceptionTypeName.Of(ex), ex.Message);
                throw;
            }
            DeckleAppSource.Log.ModuleStarted(module);
            Milestone(module);
        }

        internal void ComposeOrRefuse(string module, string refusalReason, Func<bool> compose)
        {
            DeckleAppSource.Log.ModuleStarting(module);
            bool started;
            try
            {
                started = compose();
            }
            catch (Exception ex)
            {
                DeckleAppSource.Log.ModuleFailed(module, ExceptionTypeName.Of(ex), ex.Message);
                throw;
            }
            if (!started)
            {
                DeckleAppSource.Log.ModuleRefused(module, refusalReason);
                Milestone($"{module}_refused");
                return;
            }
            DeckleAppSource.Log.ModuleStarted(module);
            Milestone(module);
        }

        internal void Skip(string module, string reason)
        {
            DeckleAppSource.Log.ModuleSkipped(module, reason);
            Milestone($"{module}_skipped");
        }

        internal void Complete()
        {
            if (TraceEnabled)
            {
                _stopwatch!.Stop();
                _milestones!.Add($"total {_stopwatch.ElapsedMilliseconds}ms");
                DeckleAppSource.Log.StartupMilestones(string.Join(" | ", _milestones));
            }
            DeckleAppSource.Log.AppReady();
        }
    }

    private void InitializeStartupFoundation(StartupContext context)
    {
        PathRedaction.AddRoot(PathRedaction.DataRootToken, AppPaths.UserDataRoot);
        AppDiagnosticsBootstrap.InitializeLocalSinks(AppPaths.DiagnosticsDirectory);
        DeckleAppSource.Log.AppStarting();
        EmitRunIdentity();
        ReportPreviousRunEnd();
        ReportRejectedSecondInstances();
        context.Milestone("diagnostics-local");

        OperationalLogAdmission.Configure(
            activity => LoggingSettingsService.Instance.Current.Verbosity(activity));
        EmitLoggingPolicy();
        context.Milestone("logging-policy");

        RegisterModulesAndReadPresence(context);
        context.Milestone("modules");

        Deckle.Core.CorpusPaths.ConfigureStorageDirectoryOverride(() =>
        {
            string s = TelemetrySettingsService.Instance.Current.StorageDirectory;
            return string.IsNullOrWhiteSpace(s) ? null : s;
        });

        AppDiagnosticsBootstrap.InitializeOperationalSinks(AppPaths.DiagnosticsDirectory);
        AppDiagnosticsBootstrap.InitializeTelemetry(AppPaths.TelemetryDirectory);
        AppDiagnosticsBootstrap.CompleteBoot();
        context.Milestone("diagnostics");

        Deckle.Diagnostics.Telemetry.TelemetryListenerBootstrap.ConfigureGates(
            () => TelemetrySettingsService.Instance.Current);

        NetworkStatusEmitter.Start();

        ReportCrashDumpCapture();

        if (DeckleAppSource.Log.IsEnabled(
                System.Diagnostics.Tracing.EventLevel.Verbose,
                (System.Diagnostics.Tracing.EventKeywords)Keywords.Lifecycle))
        {
            DeckleAppSource.Log.PathsDetail(
                AppPaths.UserDataRoot,
                AppPaths.SettingsFilePath,
                AppPaths.TelemetryDirectory,
                AppPaths.ModelsDirectory);
        }

        LaunchContextProbe.Emit();

        var toastChannel = new Deckle.Notifications.ToastChannel();
        var dispatcher = Deckle.Notifications.NotificationDispatcher.Initialize(toastChannel);
        dispatcher.Catalog.Register(Deckle.Setup.SetupNotifications.All);
        dispatcher.Catalog.Register(AnimationNotifications.All);
        dispatcher.Catalog.Register(AnytypeNotifications.All);
        Deckle.Anytype.DeletionApproval.Current = new ToastDeletionApproval();
        if (context.AutocorrectPresent)
            dispatcher.Catalog.Register(AutocorrectNotifications.All);
        context.Milestone("notifications");
    }

    private static void RegisterModulesAndReadPresence(StartupContext context)
    {
        AppModules.RegisterAll();
        context.TranscriptionPresent = ModulePresence.IsPresent(ModuleIds.Transcription);
        context.RewritePresent = ModulePresence.IsPresent(ModuleIds.Rewrite);
        context.AutocorrectPresent = ModulePresence.IsPresent(ModuleIds.Autocorrect);
        context.AmbientPresent = ModulePresence.IsPresent(ModuleIds.Ambient);
        context.TrackpadPresent = ModulePresence.IsPresent(ModuleIds.Trackpad);
        context.PrecisionScrollPresent = ModulePresence.IsPresent(ModuleIds.PrecisionScroll);
        context.OrchestrationPresent = ModulePresence.IsPresent(ModuleIds.Orchestration);
        context.AnytypePresent = ModulePresence.IsPresent(ModuleIds.Anytype);
    }

    private const string BuildConfiguration =
#if DEBUG
        "Debug";
#else
        "Release";
#endif

    private static void EmitRunIdentity()
    {
        string[] cliArgs = Environment.GetCommandLineArgs();
        DeckleAppSource.Log.RunIdentity(
            version:       CurrentDisplayVersion(),
            stage:         CurrentStage(),
            build:         BuildConfiguration,
            session:       DeckleEventSource.SessionId,
            pid:           Environment.ProcessId,
            os:            $"{Environment.OSVersion.VersionString} {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}",
            supervised:    CrashSupervisor.Supervised,
            follows_crash: CrashSupervisor.FollowsCrash is not null,
            switches:      CommandLineSwitches.Names(cliArgs.Skip(1)));
    }

    private static void ReportPreviousRunEnd()
    {
        RunMarker.PreviousRun? previous = RunMarker.Begin(
            AppPaths.DiagnosticsDirectory,
            DeckleEventSource.SessionId,
            Environment.ProcessId,
            DateTimeOffset.UtcNow);
        if (previous is null) return;

        DeckleAppSource.Log.PreviousRunEndedUncleanly(
            previous.Session,
            previous.Pid,
            previous.StartedAt?.ToString("o", System.Globalization.CultureInfo.InvariantCulture) ?? "unknown");
    }

    private const int MaxRejectedFactsListed = 10;

    private static void ReportRejectedSecondInstances()
    {
        var notes = NoteFile.Take(Path.Combine(AppPaths.DiagnosticsDirectory, SecondInstanceFileName));
        if (notes.Count == 0) return;

        if (notes.Count > MaxRejectedFactsListed)
        {
            DeckleAppSource.Log.SecondInstancesRejected(notes.Count, notes[0].At, notes[^1].At);
            return;
        }

        foreach (NoteFile.Note note in notes)
            DeckleAppSource.Log.SecondInstanceRejected(note.At, note.Text);
    }

    private static void MarkRunEnded() =>
        RunMarker.End(AppPaths.DiagnosticsDirectory, DeckleEventSource.SessionId);

    private static void EmitLoggingPolicy()
    {
        var logging = LoggingSettingsService.Instance.Current;
        DeckleAppSource.Log.LoggingPolicy(
            ambient:         logging.Verbosity(OperationalLogActivity.Ambient).ToString(),
            transcription:   logging.Verbosity(OperationalLogActivity.Transcription).ToString(),
            autocorrect:     logging.Verbosity(OperationalLogActivity.Autocorrect).ToString(),
            input:           logging.Verbosity(OperationalLogActivity.Input).ToString(),
            windowing:       logging.Verbosity(OperationalLogActivity.Windowing).ToString(),
            app_log_to_disk: logging.ApplicationLogToDisk);
    }
}

