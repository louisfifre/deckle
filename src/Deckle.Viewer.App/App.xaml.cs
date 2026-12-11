using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Hosting;
using Microsoft.UI.Xaml;

namespace Deckle.Viewer.App;

// ── Deckle Viewer ──────────────────────────────────────────────────────────────
//
// One window that shows one picture large and alone (specs/viewer). Each
// opening starts a process of its own and keeps nothing from the time before.
//
// The log is wired once the first picture is on screen, not before: the
// opening is what the person waits for, and nothing is observed before it but
// the opening's own measure, which is written once the log exists. Only the
// first copy that runs holds the log files (one writer per file); a copy
// opened beside it runs without them.
public partial class App : Application
{
    private static readonly TimeSpan FlushDeadline = TimeSpan.FromSeconds(5);

    private ViewerWindow? _window;
    private ResidentInstance? _resident;
    private bool _diagnosticsStarted;

    public App()
    {
        InitializeComponent();
        this.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            if (_diagnosticsStarted) DeckleViewerSource.Log.PictureFailed("unhandled_" + e.Exception.GetType().Name);
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            if (_diagnosticsStarted) DiagnosticsHost.Flush(FlushDeadline);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new ViewerWindow(Program.Opening, StartDiagnostics);
        _window.Closed += (_, _) => Exit();
        _ = _window.OpenFirstAsync();
    }

    // Called by the window once the first picture is on screen.
    private void StartDiagnostics()
    {
        if (_diagnosticsStarted) return;
        _resident = ResidentInstance.TryAcquire(AppIdentity.Current, out _);
        if (_resident is null) return;
        PathRedaction.AddRoot(PathRedaction.DataRootToken, AppPaths.UserDataRoot);
        DiagnosticsHost.InitializeLocalSinks(AppPaths.DiagnosticsDirectory, new HashSet<string>());
        _diagnosticsStarted = true;
        DeckleViewerSource.Log.AppStarting(ProcessVersion.Display(), Environment.ProcessId);
        DiagnosticsHost.CompleteBoot();
    }
}
