using Deckle.Movies.Views;

namespace Deckle.Movies.App;

// The walk of the pane: opened and closed, the window narrowed below the width
// the pane docks from (it then lies over the page), and the menu of a folder's
// "..." opened through the real button.
internal static partial class MoviesSelfCheck
{
    // Below NavigationPane.DefaultDockedFromWidth (641), at the window's minimum.
    private const int NarrowWidth = 640;

    private static async Task WalkPaneAsync(MoviesWindow window, string sample, MoviesCapture capture)
    {
        await capture("pane-open", async () =>
        {
            window.SetPaneOpenForReview(true);
            await Task.Delay(400);
            Check(window.IsPaneOpenForReview, "The pane did not open.");
            int folders = window.PaneFolderNamesForReview.Count;
            Check(folders == 2 && window.FolderNamesDrawnForReview == folders,
                $"The open pane draws {window.FolderNamesDrawnForReview} of {folders} folder names.");
        });

        await capture("pane-closed", async () =>
        {
            window.SetPaneOpenForReview(false);
            await Task.Delay(400);
            Check(!window.IsPaneOpenForReview, "The pane did not close.");
            Check(window.FolderNamesDrawnForReview == 0,
                $"The closed pane draws {window.FolderNamesDrawnForReview} folder names.");
        });

        // Below the docking width the pane is hidden over the page.
        await capture("narrow", async () =>
        {
            ResizeWindow(window, NarrowWidth, DrawnHeight);
            await Task.Delay(400);
            Check(window.IsPaneOverPageForReview, "The narrow window's pane is not over the page.");
            Check(!window.IsPaneOpenForReview, "The narrow window's pane is open over the page.");
        });

        await capture("narrow-pane", async () =>
        {
            window.SetPaneOpenForReview(true);
            await Task.Delay(400);
            Check(window.IsPaneOpenForReview && window.IsPaneOverPageForReview, "The pane did not open over the page.");
        });
        window.SetPaneOpenForReview(false);

        // Widened back: docked again, closed as it was left.
        ResizeWindow(window, DrawnWidth, DrawnHeight);
        await Task.Delay(400);
        Check(!window.IsPaneOverPageForReview, "The pane is still over the page after the window widened.");
        Check(!window.IsPaneOpenForReview, "The pane did not come back as it was left, closed.");

        // The folder's menu, opened by its "..." in the opened pane.
        await capture("folder-menu", async () =>
        {
            window.SetPaneOpenForReview(true);
            await Task.Delay(300);
            IReadOnlyList<string> entries = await window.OpenFolderMenuByClickForReviewAsync(sample);
            Check(entries.SequenceEqual([MoviesText.Get("Folders_Remove")]),
                $"The folder's menu holds [{string.Join(", ", entries)}].");
            await Task.Delay(300);
        }, keepPopups: true);
        window.CloseFolderMenuForReview();
    }
}
