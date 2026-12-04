using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The self-check's walk of the wait while a folder is read (spec, Window 9):
// the next read of the file tool is held after the disk answered, as the sizes'
// analysis is (SizesReview.Hold), and while it waits grey shapes must stand in
// the layout of the display shown, then give way in place to the rows once
// the read is released. One step per display (its image is the rows in place). Called from WalkFoldersAsync
// in the sample's folder, with the list shown; it leaves the window there.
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
                    // Another folder: its read waits at the gate.
                    opening = window.OpenForReviewAsync("Photos");
                    string? problem = "The read was not waited for.";
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (problem is not null && clock.Elapsed < ReadingPatience)
                    {
                        await Task.Delay(50);
                        problem = FilesReview.CheckReadingShownForReview(window);
                    }
                    if (problem is not null) throw new InvalidOperationException(problem);
                    // The shapes stay still while the read lasts; they are the image.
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
