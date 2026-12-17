using System.Diagnostics;
using Deckle.Browser.Views;
using Deckle.Contributions;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Hosting;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Deckle.Browser.App;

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
    private DispatcherQueue? _ui;
    private readonly List<BrowserWindow> _appWindows = [];
    private bool _diagnosticsStarted;
    private readonly long _startedAt = Stopwatch.GetTimestamp();
    private int _ended;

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

        AppDomain.CurrentDomain.ProcessExit += (_, _) => WriteAppEnded("process-exit");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string[] cli = Environment.GetCommandLineArgs();

        if (IsSelfCheckMode(cli))
        {
            _ = RunSelfCheckModeAsync(cli);
            return;
        }

        Uri? app = WebApps.AddressFromArguments(cli);

        _resident = ResidentInstance.TryAcquire(AppIdentity.Current, out string? residentFailure);
        if (_resident is null)
        {
            bool handed = residentFailure is null && OpenRequests.TrySend(app?.AbsoluteUri ?? "");
            NoteFile.Append(
                Path.Combine(AppPaths.DiagnosticsDirectory, SecondInstanceFileName),
                $"pid={Environment.ProcessId} | {(residentFailure is null ? "Deckle Browser is already running" : $"the resident gate could not be created ({residentFailure})")}, {(handed ? "the request went to it and " : "")}this copy exits",
                DateTimeOffset.Now);
            Exit();
            return;
        }

        StartDiagnostics();
        EnsureHost().Compose();

        _ui = DispatcherQueue.GetForCurrentThread();
        BrowserWindow.OpenApp = OpenApp;
        BrowserWindow.CloseApp = CloseApp;
        BrowserWindow.ShowBrowser = ShowBrowser;
        OpenRequests.Listen(line => _ui.TryEnqueue(() => OnRequest(line)));

        if (app is null) ShowBrowser();
        else OpenApp(app);
    }

    private void OnRequest(string line)
    {
        if (line.Length == 0) ShowBrowser();
        else if (WebApps.IsAppAddress(line, out Uri? address) && address is not null) OpenApp(address);
    }

    private BrowserWindow? ShowBrowser()
    {
        ContributionHost host = EnsureHost();
        bool wasOpen = host.IsOpen("browser");
        Window window = host.Ensure("browser");
        if (!wasOpen) window.Closed += (_, _) => QuitIfNoWindow();
        host.Open("browser");
        return window as BrowserWindow;
    }

    private void OpenApp(Uri address)
    {
        string key = WebApps.Key(address);
        if (_appWindows.FirstOrDefault(w => WebApps.Key(w.AppAddress!) == key) is { } open)
        {
            open.ShowAndActivate();
            return;
        }

        BrowserWindow window = WindowLifecycle.CreateOrLog("app", () => new BrowserWindow(address));
        _appWindows.Add(window);
        string placement = "app-" + key;
        WindowPlacement.Restore(window, placement);
        window.AppWindow.Closing += (_, _) => WindowPlacement.Save(window, placement);
        WindowTheme.Apply(window);
        window.Closed += (_, _) =>
        {
            _appWindows.Remove(window);
            QuitIfNoWindow();
        };
        window.ShowAndActivate();
    }

    private void CloseApp(Uri address)
    {
        string key = WebApps.Key(address);
        _appWindows.FirstOrDefault(w => WebApps.Key(w.AppAddress!) == key)?.Close();
    }

    private void QuitIfNoWindow()
    {
        if (_appWindows.Count == 0 && _host?.IsOpen("browser") != true) Quit();
    }

    private void StartDiagnostics()
    {
        PathRedaction.AddRoot(PathRedaction.DataRootToken, AppPaths.UserDataRoot);
        DiagnosticsHost.InitializeLocalSinks(AppPaths.DiagnosticsDirectory, CrashCompanions);
        _diagnosticsStarted = true;
        DeckleBrowserAppSource.Log.AppStarting(
            ProcessVersion.Display(), BuildConfiguration, DeckleEventSource.SessionId, Environment.ProcessId);
        DiagnosticsHost.CompleteBoot();
    }

    private ContributionHost EnsureHost() =>
        _host ??= new ContributionHost(Composition.All, new ContributionServices());

    private void Quit()
    {
        _resident?.Release();
        _resident = null;
        WriteAppEnded("quit");
        Exit();
    }

    private void WriteAppEnded(string outcome)
    {
        if (!_diagnosticsStarted || Interlocked.Exchange(ref _ended, 1) == 1) return;
        DeckleBrowserAppSource.Log.AppEnded(
            DeckleEventSource.SessionId, Environment.ProcessId, outcome, (long)Stopwatch.GetElapsedTime(_startedAt).TotalMilliseconds);
        DiagnosticsHost.Flush(FlushDeadline);
    }

    private static readonly SurvivedExceptionLedger SurvivedLedger = new();

    private void ReportSurvived(Exception exception)
    {
        if (!_diagnosticsStarted) return;
        SurvivedException seen = SurvivedLedger.Note(SurvivedExceptionOrigin.UiThread, exception);
        if (!seen.OpensIncident)
        {
            DeckleBrowserAppSource.Log.SurvivedExceptionRepeated(seen.Origin, seen.Type, seen.Site, seen.Occurrences);
            return;
        }
        DeckleBrowserAppSource.Log.SurvivedException(
            seen.Origin, seen.Type, seen.Site, PathRedaction.Redact(seen.Message));
        DeckleBrowserAppSource.Log.SurvivedStack(PathRedaction.Redact(exception.ToString()));
    }

    private void ReportUnhandled(string origin, Exception? ex)
    {
        if (!_diagnosticsStarted) return;
        DeckleBrowserAppSource.Log.UnhandledException(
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
