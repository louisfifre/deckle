using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static readonly TimeSpan ReadingPatience = TimeSpan.FromSeconds(5);

    private static async Task WalkFoldersReadingAsync(
        FoldersWindow window, Func<string, Func<Task>?, Task> capture)
    {
        foreach ((FileListDisplay display, string state) in new[]
        {
            (FileListDisplay.List, "files-reading"),
            (FileListDisplay.LargeRows, "files-reading-large-rows"),
            (FileListDisplay.Gallery, "files-reading-gallery"),
        })
        {
            await capture(state, async () =>
            {
                await FilesReview.ShowDisplayAsync(window, display);
                FilesReview.HoldReading(window);
                Task opening;
                try
                {
                    opening = window.OpenForReviewAsync("Photos");
                    string? problem = "The read was not waited for.";
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (problem is not null && clock.Elapsed < ReadingPatience)
                    {
                        await Task.Delay(50);
                        problem = FilesReview.CheckReadingShownForReview(window);
                    }
                    if (problem is not null) throw new InvalidOperationException(problem);
                    await Task.Delay(300);
                }
                finally
                {
                    FilesReview.ReleaseReading(window);
                }
                await opening;
                await Task.Delay(300);
                if (FilesReview.CheckReadingGoneForReview(window) is { } stayed) throw new InvalidOperationException(stayed);
                window.GoBackForReview();
                await Task.Delay(500);
            });
        }
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
    }
}
