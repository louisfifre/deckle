using Deckle.Core;
using Deckle.Movies.Views;

namespace Deckle.Movies.App;

// The walk of what outlives the window and of removing folders: the store read
// again by a second one, the shown folder removed, then every folder.
internal static partial class MoviesSelfCheck
{
    private static async Task WalkRemovalAsync(MoviesWindow window, string sample, MoviesCapture capture)
    {
        string moduleDirectory = AppPaths.GetModuleDirectory(MoviesContribution.ModuleId);
        string drama = Path.Combine(sample, "Drama");

        // The next start of the app reads what the window added.
        await capture("restart", () =>
        {
            var next = new FilmFolderStore(moduleDirectory);
            Check(next.Folders.Select(f => f.Path).SequenceEqual(window.Store.Folders.Select(f => f.Path), FolderPaths.Comparer),
                "A second store on the module directory does not read the folders the window added.");
            Check(next.Folders.Count == 2, $"The second store reads {next.Folders.Count} folders, not 2.");
            return Task.CompletedTask;
        });

        // The folder shown goes: the page moves to the one that takes its place.
        await capture("removed", async () =>
        {
            await window.ShowFolderForReviewAsync(sample);
            await SettleAsync(window);
            await window.RemoveFolderForReviewAsync(sample);
            // The removed item is out of the pane and the garbage collector
            // runs right behind: the pane still closes and opens.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            window.SetPaneOpenForReview(false);
            window.SetPaneOpenForReview(true);
            await SettleAsync(window);
            Check(window.Store.Folders.Count == 1 && window.PaneFolderNamesForReview.SequenceEqual(["Drama"]),
                "The pane does not hold the one folder left.");
            Check(window.ShownHeadingForReview == "Drama", $"The page after the removal is \"{window.ShownHeadingForReview}\", not Drama.");
            Check(window.ShownFilmCountForReview == 2, "The neighbour's page does not list its 2 films.");
            Check(new FilmFolderStore(moduleDirectory).Folders.Count == 1, "The removal was not written.");
        });

        // The last folder goes: the empty state is back, on All films.
        await capture("removed-all", async () =>
        {
            await window.RemoveFolderForReviewAsync(drama);
            await SettleAsync(window);
            Check(!window.HasFilmFolders && window.PaneFolderNamesForReview.Count == 0, "A folder is left after every removal.");
            Check(window.ShownHeadingForReview == MoviesText.Get("Nav_AllFilms"), "The page after the last removal is not All films.");
            Check(window.IsEmptyAddButtonShownForReview, "The empty state is not back after the last removal.");
            Check(new FilmFolderStore(moduleDirectory).Folders.Count == 0, "The last removal was not written.");
        });
    }
}
