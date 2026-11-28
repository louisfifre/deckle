using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using Deckle.Contributions;
using Deckle.Core;
using Deckle.Hosting.SelfCheck;
using Deckle.Movies.Views;
using Deckle.Vision;

namespace Deckle.Movies.App;

// The self-check's walk of Deckle Movies window. It presses every gesture the
// shell has, in an order where each state is reached from the ones before; each
// state is photographed and asserted. The run's data root is fresh, so the
// window first opens on All films with no folder: the empty state. A sample
// folder of invented films made under that root (SampleFilms, nothing from the
// person's disk) is then added the way the picker adds one: the folder picker
// is a system dialog the walk cannot press, so it drives the method the picker
// calls once it returns.
//
//   MoviesSelfCheck.Folders.cs  empty, folder, folder-again, all-films, nested, unreachable
//   MoviesSelfCheck.Sheets.cs   the film sheet's states, and Back to the list
//   MoviesSelfCheck.Pane.cs     the pane open, closed, narrow, and a folder's menu
//   MoviesSelfCheck.Removal.cs  restart, removed, removed-all
//
// A state that fails to show fails its image, and so the run.
internal static partial class MoviesSelfCheck
{
    // Reaches a state, then photographs it when the gate says so. A menu or a
    // popup a state keeps open is kept through the photograph (keepPopups).
    private delegate Task MoviesCapture(string state, Func<Task>? reach = null, bool keepPopups = false);

    // The size the window is drawn at, in DIPs.
    private const int DrawnWidth = 1280;
    private const int DrawnHeight = 800;

    // Run by the harness through MoviesContribution (MoviesWalkContext). With a view for target,
    // the walk is played up to it and ends there (SelfCheckWalkGate): that end
    // is not a failure.
    internal static async Task RunMoviesWalkAsync(MoviesWalkContext context)
    {
        var gate = new SelfCheckWalkGate(context.TargetView);
        try { await WalkMoviesAsync(context.Host, context.Report, context.Run, context.OutputFolder, context.Step, gate); }
        catch (OperationCanceledException) when (gate.Done) { }
        if (context.TargetView is not null && !gate.Reached) context.Report.Views = gate.Offered;
    }

    private static async Task WalkMoviesAsync(
        ContributionHost host, SelfCheckReport report, InterfaceCaptureRun run, string outputFolder, Action<string> step,
        SelfCheckWalkGate gate)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var window = (MoviesWindow)host.Ensure("movies");
        OffscreenWindow.ShowInactive(window);
        bool loaded = await WaitUntilLoadedAsync(window);

        // Every state is reached; the gate says which ones get a picture, and
        // ends the walk once a targeted state has its own.
        async Task CaptureAsync(string state, Func<Task>? reach, bool keepPopups)
        {
            gate.ThrowIfDone();
            bool photographed = gate.Photographs(state);
            step($"movies/{state}");
            var stateClock = System.Diagnostics.Stopwatch.StartNew();
            if (!loaded)
            {
                report.Surfaces.Add(new SelfCheckSurface("movies", state, null, false, clock.ElapsedMilliseconds, null, 0, 0, "window-capture"));
                return;
            }
            try
            {
                if (reach is not null) await reach();
                await Task.Delay(400);
            }
            catch (Exception ex)
            {
                report.Surfaces.Add(new SelfCheckSurface("movies", state, null, false, stateClock.ElapsedMilliseconds, null, 0, 0,
                    "window-capture", Error: $"{ex.GetType().Name}: {ex.Message}"));
                report.Save(outputFolder);
                return;
            }
            if (!photographed) return;
            (int closed, int left) = keepPopups ? (0, 0) : await CloseTransientPopupsAsync(window);
            report.Surfaces.Add(await CaptureWindowFrameAsync(
                run, window, "movies", state, null, true, stateClock.ElapsedMilliseconds, closed, left));
            report.Save(outputFolder);
        }
        MoviesCapture capture = CaptureAsync;

        // The sample is made before the first state and added from the second.
        string sample = Path.Combine(AppPaths.UserDataRoot, "self-check-sample");
        SampleFilms.Create(sample);

        await WalkFoldersAsync(window, sample, capture);
        await WalkSheetsAsync(window, gate, capture);
        await WalkNestedAndUnreachableAsync(window, sample, capture);
        await WalkPaneAsync(window, sample, capture);
        await WalkRemovalAsync(window, sample, capture);
    }

    // A state that does not hold ends its reach with this, which the capture
    // writes into the surface's error.
    private static void Check(bool holds, string what)
    {
        if (!holds) throw new InvalidOperationException(what);
    }

    // The window waits for the page's listing, then for the frames that draw it.
    private static async Task SettleAsync(MoviesWindow window, int milliseconds = 300)
    {
        await window.WaitForListingForReviewAsync();
        await Task.Delay(milliseconds);
    }

    private static void ResizeWindow(MoviesWindow window, int widthDip, int heightDip)
    {
        double scale = window.Content.XamlRoot?.RasterizationScale ?? 1.0;
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(widthDip * scale), (int)(heightDip * scale)));
    }
}
