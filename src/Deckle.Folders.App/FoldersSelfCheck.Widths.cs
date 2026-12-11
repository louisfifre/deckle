using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersWidthsAsync(
        FoldersWindow window, string sample, Func<string, Func<Task>?, Task> capture)
    {
        await capture("width-960", async () =>
        {
            await window.AddFolderForReviewAsync(sample);
            await window.OpenForReviewAsync(Path.Combine("Photos", "2026", "2026-06-14 Mariage"));
            await window.ShowToolForReviewAsync("photos");
            await window.SelectForReviewAsync("DSC_0207.JPG");
            window.SetPaneOpenForReview(false);
            ResizeFolders(window, 960, FoldersDrawnHeight);
            await Task.Delay(400);
        });
        await capture("width-640", async () =>
        {
            ResizeFolders(window, 640, FoldersDrawnHeight);
            await Task.Delay(400);
            RequireBar(window.AddressShowsLastSegmentForReview,
                "At 640 the address does not show the folder the person is in.");
        });
        await capture("width-640-pane", async () =>
        {
            window.SetPaneOpenForReview(true);
            await Task.Delay(400);
        });
        RequireBar(window.FolderTreeOverflowForReview() is { Count: 0 },
            $"At 640 with the pane open the folder tree draws names past its edge instead of ending them with an ellipsis: {string.Join(", ", window.FolderTreeOverflowForReview())}.");
        window.SetPaneOpenForReview(false);
        await capture("width-640-details", async () =>
        {
            window.SetDetailsOnForReview(true);
            await Task.Delay(400);
        });
        window.SetDetailsOnForReview(false);

        await capture("width-500", async () =>
        {
            ResizeFolders(window, 500, FoldersDrawnHeight);
            await Task.Delay(400);
            RequireBar(window.AddressShowsLastSegmentForReview,
                "At 500 the address does not show the folder the person is in.");
        });
        await capture("width-500-details", async () =>
        {
            window.SetDetailsOnForReview(true);
            await Task.Delay(400);
        });
        window.SetDetailsOnForReview(false);

        ResizeFolders(window, FoldersDrawnWidth, FoldersDrawnHeight);
        await Task.Delay(400);
        await window.ShowToolForReviewAsync("files");
    }
}
