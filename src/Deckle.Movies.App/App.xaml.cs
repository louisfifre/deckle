using Deckle.Contributions;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Hosting;
using Microsoft.UI.Xaml;

namespace Deckle.Movies.App;

public partial class App : Application
{
    private static readonly TimeSpan FlushDeadline = TimeSpan.FromSeconds(5);

    private const string SecondInstanceFileName = "second-instance.txt";

    private const string BuildConfiguration =
#if DEBUG
        "Debug";
#else
        "Release";
#endif

    private static readonly HashSet<string> CrashCompanions = [];

    private ResidentInstance? _resident;
    private ContributionHost? _host;
    private bool _diagnosticsStarted;

    public App()
    {
        InitializeComponent();

        this.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            ReportSurvived(e.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ReportUnhandled("app_domain", e.ExceptionObject as Exception);

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            if (!_diagnosticsStarted) return;
            DeckleMoviesAppSource.Log.AppEnded(DeckleEventSource.SessionId, Environment.ProcessId);
            DiagnosticsHost.Flush(FlushDeadline);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string[] cli = Environment.GetCommandLineArgs();

        if (IsSelfCheckMode(cli))
        {
            _ = RunSelfCheckModeAsync(cli);
            return;
        }

        _resident = ResidentInstance.TryAcquire(AppIdentity.Current, out string? residentFailure);
        if (_resident is null)
        {
            NoteFile.Append(
                Path.Combine(AppPaths.DiagnosticsDirectory, SecondInstanceFileName),
                $"pid={Environment.ProcessId} | {(residentFailure is null ? "Deckle Movies is already running" : $"the resident gate could not be created ({residentFailure})")}, this copy exits",
                DateTimeOffset.Now);
            Exit();
            return;
        }

        StartDiagnostics();
        ContributionHost host = EnsureHost();
        host.Compose();

        Window window = host.Ensure("movies");
        window.Closed += (_, _) => Quit();
        host.Open("movies");
    }

    private void StartDiagnostics()
    {
        PathRedaction.AddRoot(PathRedaction.DataRootToken, AppPaths.UserDataRoot);
        DiagnosticsHost.InitializeLocalSinks(AppPaths.DiagnosticsDirectory, CrashCompanions);
        _diagnosticsStarted = true;
        DeckleMoviesAppSource.Log.AppStarting(
            ProcessVersion.Display(), BuildConfiguration, DeckleEventSource.SessionId, Environment.ProcessId);
        DiagnosticsHost.CompleteBoot();
    }

    private ContributionHost EnsureHost() =>
        _host ??= new ContributionHost(Composition.All, new ContributionServices());

    private void Quit()
    {
        _resident?.Release();
        _resident = null;
        Exit();
    }

    private static readonly SurvivedExceptionLedger SurvivedLedger = new();

    private void ReportSurvived(Exception exception)
    {
        if (!_diagnosticsStarted) return;
        SurvivedException seen = SurvivedLedger.Note(SurvivedExceptionOrigin.UiThread, exception);
        if (!seen.OpensIncident)
        {
            DeckleMoviesAppSource.Log.SurvivedExceptionRepeated(seen.Origin, seen.Type, seen.Site, seen.Occurrences);
            return;
        }
        DeckleMoviesAppSource.Log.SurvivedException(
            seen.Origin, seen.Type, seen.Site, PathRedaction.Redact(seen.Message));
        DeckleMoviesAppSource.Log.SurvivedStack(PathRedaction.Redact(exception.ToString()));
    }

    private void ReportUnhandled(string origin, Exception? ex)
    {
        if (!_diagnosticsStarted) return;
        DeckleMoviesAppSource.Log.UnhandledException(
            origin, ExceptionTypeName.Of(ex, "(unknown)"), ex?.Message ?? "(no message)");
        DiagnosticsHost.Flush(FlushDeadline);
    }

    private sealed class ContributionServices : IContributionHostServices
    {
        public Window CreateOrLog(string name, Func<Window> create)
            => WindowLifecycle.CreateOrLog(name, create);

        public void Place(Window window, string name)
        {
            WindowPlacement.Restore(window, name);
            window.AppWindow.Closing += (_, _) => WindowPlacement.Save(window, name);
        }

        public void ApplyTheme(Window window) => WindowTheme.Apply(window);

        public void WhenClosed(Window window, Action closed)
            => window.Closed += (_, _) => closed();

        public void WindowOpened(string name) { }

        public string ModuleDirectory(string moduleId) => AppPaths.GetModuleDirectory(moduleId);

        public bool IsModulePresent(string moduleId) => true;

        public bool DeveloperModeEnabled => true;

        public void OpenSettingsPage(string pageTag) { }
    }
}
