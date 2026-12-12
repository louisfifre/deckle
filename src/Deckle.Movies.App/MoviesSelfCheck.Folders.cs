using Deckle.Core;
using Deckle.Movies.Views;

namespace Deckle.Movies.App;

// The walk of the added folders and their lists: the empty state, a folder
// added, the same folder added again, All films, a folder nested in another,
// and a folder that vanished from the disk.
internal static partial class MoviesSelfCheck
{
    // The invented films' names, as the list shows them.
    private static readonly string[] SampleNames =
        ["broken", "Harbour Lights", "night-train-1987", "Paper Moon Station", "Snow Garden"];

    private static async Task WalkFoldersAsync(MoviesWindow window, string sample, MoviesCapture capture)
    {
        await capture("empty", async () =>
        {
            await SettleAsync(window);
            Check(!window.HasFilmFolders, "The window already holds a folder at the start of the walk.");
            Check(!window.CanGoBackForReview, "Back is enabled on the first page.");
            Check(window.ShownHeadingForReview == MoviesText.Get("Nav_AllFilms"), "The first page is not All films.");
            Check(window.ShownFilmCountForReview == 0, "The empty state lists films.");
            Check(window.IsEmptyAddButtonShownForReview, "The empty state does not draw its Add button.");
        });

        string name = Path.GetFileName(FolderPaths.Normalize(sample));
        await capture("folder", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            await SettleAsync(window);
            Check(window.Store.Folders.Count == 1, "The picked folder is not the one added folder.");
            Check(window.PaneFolderNamesForReview.SequenceEqual([name]), "The pane does not hold the folder's item.");
            Check(window.ShownHeadingForReview == name, "The page's heading is not the folder's name.");
            Check(window.ShownFilmCountForReview == SampleFilms.FilmCount,
                $"The folder's page shows {window.ShownFilmCountForReview} films, not {SampleFilms.FilmCount}.");
            CheckSampleList(window);
            Check(!window.IsEmptyAddButtonShownForReview, "The empty state is still drawn with a folder added.");
            Check(window.CanGoBackForReview, "Back is not enabled after the folder's page opened.");
        });

        // The same folder, written in another case and with a trailing
        // separator, from another page: no second item, and its page shows.
        await capture("folder-again", async () =>
        {
            await window.ShowAllFilmsForReviewAsync();
            await SettleAsync(window);
            await window.AddFolderForReviewAsync(sample.ToUpperInvariant() + Path.DirectorySeparatorChar);
            await SettleAsync(window);
            Check(window.Store.Folders.Count == 1, "The same folder was added twice.");
            Check(window.PaneFolderNamesForReview.Count == 1, "The pane holds a second item for the same folder.");
            Check(window.ShownHeadingForReview == name, "Adding the folder again does not show its page.");
            Check(window.ShownFilmCountForReview == SampleFilms.FilmCount,
                $"The folder's page shows {window.ShownFilmCountForReview} films after the second add.");
        });

        await capture("all-films", async () =>
        {
            await window.ShowAllFilmsForReviewAsync();
            await SettleAsync(window);
            Check(window.ShownHeadingForReview == MoviesText.Get("Nav_AllFilms"), "All films does not show its heading.");
            Check(window.ShownFilmCountForReview == SampleFilms.FilmCount,
                $"All films shows {window.ShownFilmCountForReview} films, not {SampleFilms.FilmCount}.");
            CheckSampleList(window);
        });
    }

    // The folder 'Drama' of the sample, added too: its films belong to both
    // folders and All films lists each once. Then a folder made for the walk and
    // deleted from the disk.
    private static async Task WalkNestedAndUnreachableAsync(MoviesWindow window, string sample, MoviesCapture capture)
    {
        string drama = Path.Combine(sample, "Drama");
        await capture("nested", async () =>
        {
            await window.AddFolderForReviewAsync(drama);
            await SettleAsync(window);
            Check(window.Store.Folders.Count == 2 && window.PaneFolderNamesForReview.Count == 2,
                "The nested folder is not a second added folder.");
            Check(window.ShownFilmCountForReview == 2, $"The Drama page shows {window.ShownFilmCountForReview} films, not 2.");

            await window.ShowAllFilmsForReviewAsync();
            await SettleAsync(window);
            Check(window.ShownFilmCountForReview == SampleFilms.FilmCount,
                $"All films shows {window.ShownFilmCountForReview} films with a nested folder, not {SampleFilms.FilmCount}.");
            Check(window.ShownFilmNamesForReview.Distinct().Count() == SampleFilms.FilmCount, "All films lists a film twice.");

            await window.ShowFolderForReviewAsync(drama);
            await SettleAsync(window);
            Check(window.ShownFilmCountForReview == 2, "The Drama page does not list 2 films when shown again.");
        });

        string vanished = Path.Combine(AppPaths.UserDataRoot, "self-check-vanished");
        await capture("unreachable", async () =>
        {
            Directory.CreateDirectory(vanished);
            await window.AddFolderForReviewAsync(vanished);
            await SettleAsync(window);
            await window.ShowAllFilmsForReviewAsync();
            await SettleAsync(window);
            Directory.Delete(vanished, recursive: true);
            await window.ShowFolderForReviewAsync(vanished);
            await SettleAsync(window);
            Check(window.IsUnreachableNoticeShownForReview, "The folder's page does not say the folder cannot be reached.");
            Check(window.UnreachableTitleForReview == MoviesText.Get("Unreachable_Folder_Title"),
                "The folder's notice does not carry its title.");
            Check(window.ShownFilmCountForReview == 0, "A folder that cannot be reached lists films.");
        });

        await capture("unreachable-all", async () =>
        {
            await window.ShowAllFilmsForReviewAsync();
            await SettleAsync(window);
            Check(window.IsUnreachableNoticeShownForReview, "All films does not say a folder cannot be reached.");
            Check(window.UnreachableTitleForReview == "1 folder can't be reached",
                $"All films' notice reads \"{window.UnreachableTitleForReview}\".");
            Check(window.ShownFilmCountForReview == SampleFilms.FilmCount,
                "All films loses films of the folders that can be reached.");
        });

        // Gone from the pane: the states that follow show the two reachable folders.
        await window.RemoveFolderForReviewAsync(vanished);
        await SettleAsync(window, 100);
        Check(window.Store.Folders.Count == 2, "The vanished folder is still among the added ones.");
    }

    // What the sample folder's list must show, in the order the list sorts by.
    private static void CheckSampleList(MoviesWindow window)
    {
        IReadOnlyList<string> names = window.ShownFilmNamesForReview;
        List<string> sorted = [.. names];
        sorted.Sort(StringComparer.CurrentCultureIgnoreCase);
        Check(names.SequenceEqual(sorted), $"The films are not sorted by name: {string.Join(", ", names)}.");
        Check(names.OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(SampleNames.OrderBy(n => n, StringComparer.Ordinal)),
            $"The list shows other films than the sample's: {string.Join(", ", names)}.");

        int broken = names.ToList().IndexOf("broken");
        Check(window.ShownFilmDetailsForReview[broken] == "Not a Matroska file",
            $"The unreadable film's row says \"{window.ShownFilmDetailsForReview[broken]}\".");
    }
}
