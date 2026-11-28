using Deckle.Hosting.SelfCheck;
using Deckle.Movies.Views;

namespace Deckle.Movies.App;

// The walk of a film's sheet, opened from the list as a click opens it; Back
// brings the list again.
internal static partial class MoviesSelfCheck
{
    private static async Task WalkSheetsAsync(MoviesWindow window, SelfCheckWalkGate gate, MoviesCapture capture)
    {
        // From the list a film's sheet opens as a click opens it; Back brings the list again.
        async Task OpenSheet(string displayName, bool fromSheet)
        {
            if (fromSheet)
            {
                await window.GoBackForReviewAsync();
                await window.WaitForListingForReviewAsync();
                Check(window.IsListShownForReview, "Back from a sheet does not show the list.");
            }
            await window.OpenFilmForReviewAsync(displayName);
            Check(window.IsSheetShownForReview, $"The sheet of \"{displayName}\" is not shown.");
            Check(window.CanGoBackForReview, "Back is not enabled on a sheet.");
        }

        await capture("sheet", async () =>
        {
            await OpenSheet("night-train-1987", fromSheet: false);
            var rows = window.SheetRowsForReview;
            Check(rows.Any(r => r.Section.Contains("Audio") && r.Label == "Channels" && r.Value == "1" && r.FormatDefault),
                "The audio track's Channels is not shown as 1, format default.");
            Check(rows.Any(r => r.Section.Contains("Audio") && r.Label == "Language" && r.Value == "eng" && r.FormatDefault),
                "The audio track's Language is not shown as eng, format default.");
        });

        await capture("sheet-written", async () =>
        {
            await OpenSheet("Harbour Lights", fromSheet: true);
            var audio = window.SheetRowsForReview
                .Where(r => r.Section.Contains("Audio") && (r.Label == "Channels" || r.Label == "Sampling frequency"))
                .ToArray();
            Check(audio.Length > 0, "The sheet of a film that writes its audio shows no Channels or Sampling frequency.");
            Check(audio.All(r => !r.FormatDefault), "A Channels or Sampling frequency the file wrote is shown as format default.");
        });

        await capture("sheet-unreadable", async () =>
        {
            await OpenSheet("broken", fromSheet: true);
            Check(window.IsSheetFailureShownForReview, "The sheet of a film that cannot be read does not say so.");
        });

        gate.ThrowIfDone();
        await window.GoBackForReviewAsync();
        await SettleAsync(window, 100);
        Check(window.IsListShownForReview && !window.IsSheetShownForReview, "Back from the sheet does not show the list again.");
        Check(window.ShownFilmCountForReview == SampleFilms.FilmCount,
            $"The list after Back shows {window.ShownFilmCountForReview} films, not {SampleFilms.FilmCount}.");
    }
}
