using System.Diagnostics;
using Deckle.Browser.Views;
using Deckle.Contributions;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Hosting;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Deckle.Browser.App;

// ── Deckle Browser ───────────────────────────────────────────────────────────────
//
// The Browser window as an app of its own, built on the core libraries and the
// host kit (Deckle.Hosting) the published Deckle is built on, so the
// maintainer can try it without the published Deckle carrying any of it.
//
// What it is: the browser's window, and the windows of the sites installed as
// apps (DeckleBrowser.exe --app <address>), in one process. The app owns its identity
// ("browser": Program.cs), hence its own data root (<suite root>\appsrowser), its
// own log folder (<suite root>\diagnosticsrowser) and its own resident mutex,
// so it runs beside the maintainer's Deckle and touches none of its files.
// One copy runs at a time: a second one hands its request to it (OpenRequests)
// and exits. Closing the last window, the browser's or an app's, ends the app.
//
// What it does not have yet, on purpose, for a first cut: a tray icon, a
// crash supervisor, the hand-off of a prod update, a Settings window (the
// theme follows the system) and the Log window (the log is read from the
// files). Started by hand, from its folder.
public partial class App : Application
{
    // Long enough for a healthy disk to drain a full queue, short enough that
    // a crash never looks like a hang.
    private static readonly TimeSpan FlushDeadline = TimeSpan.FromSeconds(5);

    private const string SecondInstanceFileName = "second-instance.txt";

    private const string BuildConfiguration =
#if DEBUG
        "Debug";
#else
        "Release";
#endif

    // The crash detail is Verbose, so a level predicate alone would split a
    // crash across files; the log allowlists it by name.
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

        // As in the published Deckle, the UI framework's net marks the
        // exception handled and the app goes on, degraded: it is reported as
        // one incident per exception type and site. The AppDomain net is the
        // one that ends the process, and it keeps its Error.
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

        // The self-check is a separate mode, before the ownership below: it
        // runs beside a resident Deckle Browser, on a data root of its own.
        if (IsSelfCheckMode(cli))
        {
            _ = RunSelfCheckModeAsync(cli);
            return;
        }

        Uri? app = WebApps.AddressFromArguments(cli);

        // One copy at a time. The copy turned away hands its request to the
        // running one; it has no sink (the resident one holds the log open),
        // so it leaves a note beside it.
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

    // A later copy's request: an empty line asks for the browser, an address
    // for its app.
    private void OnRequest(string line)
    {
        if (line.Length == 0) ShowBrowser();
        else if (WebApps.IsAppAddress(line, out Uri? address) && address is not null) OpenApp(address);
    }

    // The browser's window, opened and brought forward.
    private BrowserWindow? ShowBrowser()
    {
        ContributionHost host = EnsureHost();
        bool wasOpen = host.IsOpen("browser");
        Window window = host.Ensure("browser");
        // The host forgets the window first (it hooked Closed when it made it).
        if (!wasOpen) window.Closed += (_, _) => QuitIfNoWindow();
        host.Open("browser");
        return window as BrowserWindow;
    }

    // An app's window, or the one already open for the same site, brought
    // forward. Its place on the screen is kept per site.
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

    // The local log files and the boot record, before anything else logs.
    private void StartDiagnostics()
    {
        PathRedaction.AddRoot(PathRedaction.DataRootToken, AppPaths.UserDataRoot);
        DiagnosticsHost.InitializeLocalSinks(AppPaths.DiagnosticsDirectory, CrashCompanions);
        _diagnosticsStarted = true;
        DeckleBrowserAppSource.Log.AppStarting(
            ProcessVersion.Display(), BuildConfiguration, DeckleEventSource.SessionId, Environment.ProcessId);
        DiagnosticsHost.CompleteBoot();
    }

    // The composition becomes a host on first use: a wrong composition refuses
    // the start there, before any window exists.
    private ContributionHost EnsureHost() =>
        _host ??= new ContributionHost(Composition.All, new ContributionServices());

    private void Quit()
    {
        _resident?.Release();
        _resident = null;
        WriteAppEnded("quit");
        Exit();
    }

    // Trap: an end written from AppDomain.ProcessExit did not reach the log. On
    // 3 December no run's log held an AppEnded, the self-check's included,
    // although its exit runs that handler and flushes: the runtime most likely
    // turns its event listeners off as the process starts to exit. So the end is
    // written on each way out, before the exit; ProcessExit stays as the net for
    // an exit that took none of them. Written once.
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
        // An exception message can quote a path under the user's profile.
        DeckleBrowserAppSource.Log.SurvivedException(
            seen.Origin, seen.Type, seen.Site, PathRedaction.Redact(seen.Message));
        DeckleBrowserAppSource.Log.SurvivedStack(PathRedaction.Redact(exception.ToString()));
    }

    private void ReportUnhandled(string origin, Exception? ex)
    {
        if (!_diagnosticsStarted) return;
        DeckleBrowserAppSource.Log.UnhandledException(
            origin, ex?.GetType().Name ?? "(unknown)", ex?.Message ?? "(no message)");
        DiagnosticsHost.Flush(FlushDeadline);
    }

    // What the host runner asks of this application: the window mechanics of
    // the kit, over this app's own data root. There is no Settings window, no
    // module presence choice and no developer mode here, so a window of the
    // composition opens whatever those would say.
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
