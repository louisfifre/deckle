using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using Deckle.Contributions;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Movies.Views;
using Deckle.Vision;

namespace Deckle.Movies.App;

internal static partial class MoviesSelfCheck
{
    private delegate Task MoviesCapture(string state, Func<Task>? reach = null, bool keepPopups = false);

    private const int DrawnWidth = 1280;
    private const int DrawnHeight = 800;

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
                    "window-capture", Error: $"{ExceptionTypeName.Of(ex)}: {ex.Message}"));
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

        string sample = Path.Combine(AppPaths.UserDataRoot, "self-check-sample");
        SampleFilms.Create(sample);

        await WalkFoldersAsync(window, sample, capture);
        await WalkSheetsAsync(window, gate, capture);
        await WalkNestedAndUnreachableAsync(window, sample, capture);
        await WalkPaneAsync(window, sample, capture);
        await WalkRemovalAsync(window, sample, capture);
    }

    private static void Check(bool holds, string what)
    {
        if (!holds) throw new InvalidOperationException(what);
    }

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
