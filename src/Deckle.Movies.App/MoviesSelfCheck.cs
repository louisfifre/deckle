using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using Deckle.Contributions;
using Deckle.Core;
using Deckle.Hosting.SelfCheck;
using Deckle.Movies.Views;
using Deckle.Vision;

namespace Deckle.Movies.App;

// The self-check's walk of Deckle Movies window. The run's data root is fresh,
// so the window first opens on All films with no folder: the empty state.
// Then a sample folder of invented films made under that root (SampleFilms,
// nothing from the person's disk) is added the way the picker adds one, and
// the window is photographed on that folder's page and on All films.
// A state that fails to show fails its image, and so the run.
internal static class MoviesSelfCheck
{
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
        async Task Capture(string state, Func<Task>? reach = null)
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
            (int closed, int left) = await CloseTransientPopupsAsync(window);
            report.Surfaces.Add(await CaptureWindowFrameAsync(
                run, window, "movies", state, null, true, stateClock.ElapsedMilliseconds, closed, left));
            report.Save(outputFolder);
        }

        static void Check(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        // A run kept with -KeepData may already hold the sample: the empty
        // state is then not there to photograph.
        if (!window.HasFilmFolders) await Capture("empty");

        string sample = Path.Combine(AppPaths.UserDataRoot, "self-check-sample");
        SampleFilms.Create(sample);

        await Capture("folder", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            await window.WaitForListingForReviewAsync();
            Check(window.ShownFilmCountForReview == SampleFilms.FilmCount,
                $"The folder's page shows {window.ShownFilmCountForReview} films, not {SampleFilms.FilmCount}.");
        });

        await Capture("all-films", async () =>
        {
            await window.ShowAllFilmsForReviewAsync();
            await window.WaitForListingForReviewAsync();
            Check(window.ShownFilmCountForReview == SampleFilms.FilmCount,
                $"All films shows {window.ShownFilmCountForReview} films, not {SampleFilms.FilmCount}.");
        });
    }
}
