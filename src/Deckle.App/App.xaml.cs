using Deckle.App;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Diagnostics.Telemetry;
using Deckle.Hud;
using Deckle.Lighting.Ambient;
using Deckle.Modules;
using Deckle.Setup;
using Deckle.Shell;
using Deckle.Shell.Foreground;
using Deckle.Shell.TaskbarCover;
using Deckle.Shell.TrayMenu;
using Deckle.Transcription;

namespace Deckle.App;

public partial class App : Microsoft.UI.Xaml.Application
{
    private MessageOnlyHost? _messageHost;
    private SessionEndWatcher? _sessionEndWatcher;
    private CursorMovementSignal? _cursorSignal;
    private ForegroundWatcher? _foregroundWatcher;
    private HotkeyManager? _hotkeyManager;
    private LogWindow? _logWindow;

    private Settings.SettingsWindow? _settingsWindow;
    private HudWindow? _hudWindow;
    private HudOverlayManager? _overlayManager;
    private TrayIconManager? _tray;
    private TrayMenuHost? _trayDeveloperMenu;
    private TrayMenuHost? _trayActions;
    private TranscriptionEngine? _engine;
    private AmbientEngine? _ambientEngine;

    internal static AmbientEngine? AmbientEngine => (Current as App)?._ambientEngine;

    private bool _lastRecordingState;

    private static readonly TimeSpan CrashFlushDeadline = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ExitFlushDeadline = TimeSpan.FromSeconds(5);

    public App()
    {
        InitializeComponent();

        this.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            if (SurvivedExceptionReporter.Report(SurvivedExceptionOrigin.UiThread, e.Exception))
                AppDiagnosticsBootstrap.Flush(CrashFlushDeadline);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var ex = e.ExceptionObject as Exception;
            string exType = ExceptionTypeName.Of(ex, "(unknown)");
            string exMessage = ex?.Message ?? "(no message)";
            DeckleAppSource.Log.CrashAppDomain(exType, exMessage);
            DeckleAppSource.Log.CrashAppDomainDetail(exType, exMessage);
            DeckleAppSource.Log.CrashStackTrace(ex?.StackTrace ?? "(no stack)");
            AppDiagnosticsBootstrap.Flush(CrashFlushDeadline);
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            var inner = e.Exception.Flatten().InnerExceptions;
            if (inner.Count == 0)
                SurvivedExceptionReporter.Report(SurvivedExceptionOrigin.UnobservedTask, e.Exception);
            foreach (Exception ex in inner)
                SurvivedExceptionReporter.Report(SurvivedExceptionOrigin.UnobservedTask, ex);
            e.SetObserved();
        };

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            DeckleAppSource.Log.ProcessExit();
            MarkRunEnded();
            AppDiagnosticsBootstrap.Flush(ExitFlushDeadline);
        };
    }

    protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        if (TryEnterInstallMode()) return;

        if (TryEnterSelfCheckMode()) return;

        if (!TryAcquireResidentOwnership())
        {
            NoteSecondInstanceRejected();
            Exit();
            return;
        }

        var context = new StartupContext();
        try
        {
            InitializeStartupFoundation(context);
            InitializeStartupModules(context);
            WireStartupSettings(context);
            InitializeStartupShell(context);
        }
        catch (Exception ex)
        {
            EndFailedStartup(ex);
            return;
        }
        ApplyStartupPreferencesAndArguments(context);
    }

    private static void EndFailedStartup(Exception ex)
    {
        DeckleAppSource.Log.StartupFailed(ExceptionTypeName.Of(ex), ex.Message);
        DeckleAppSource.Log.CrashStackTrace(ex.ToString());
        AppDiagnosticsBootstrap.Flush(CrashFlushDeadline);
        Environment.Exit(CrashRelaunchPolicy.StartupFailedExitCode);
    }

}
