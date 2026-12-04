using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The self-check's walk of the file tool's states no board draws (spec, Open
// 33), called from WalkFoldersAsync once the three displays are photographed:
// several items selected with the panel of the group, in each display, which
// keeps the selection; the sample's very long name selected, in each display,
// its tooltip checked against its ellipsis since no image keeps a popup open; and the sample's
// empty folder; then the panel hidden by its toggle, and shown with nothing
// selected. Nothing is opened nor sent to the Recycle Bin. It ends where
// it began: in the root of the sample, in the list, "notes-2023.zip"
// selected, so the states after it see what they saw before.
internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersFileSelectionAsync(
        FoldersWindow window, Func<string, Func<Task>?, Task> capture)
    {
        // One click on a folder with Windows' click mode forced to single
        // opens it (spec, "Moving among folders" 7); back, with the item
        // selected again, so the states below see what they saw before. No
        // image: the walk checks the behaviour.
        await FilesReview.SingleClickOpensAsync(window, "Documents");
        await window.OpenForReviewAsync("..");
        await window.SelectForReviewAsync("notes-2023.zip");

        // A file that is not a photo marked Delete through the command the
        // menu calls (spec, "Marking files to keep or delete" 1 to 3): its row
        // shows the sign and the word, in each display, and its accessible name
        // says it. The mark is then cleared, and the row shows nothing of it.
        const string marked = "Tarifs-2026.pdf";
        await capture("files-marked", () => FilesReview.MarkAsync(window, marked, FileMark.Delete));
        await capture("files-marked-large-rows", async () =>
        {
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.LargeRows);
            await FilesReview.MarkAsync(window, marked, FileMark.Delete);
        });
        await capture("files-marked-gallery", async () =>
        {
            await FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery);
            await FilesReview.MarkAsync(window, marked, FileMark.Delete);
        });
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        await FilesReview.MarkAsync(window, marked, FileMark.None);

        // The bar's sort and grouping, set through the handlers its menus call
        // (spec, "Moving among folders" 7): Size descending puts the biggest
        // file first after the folders, and Group Type makes one section per
        // family, the folders in a first one, each header with its count. The
        // walk then puts the order and the grouping back for the states below.
        await capture("files-sorted-grouped", () => FilesReview.SortAndGroupAsync(
            window, FileSortKey.Size, true, FileGrouping.Type, "notes-2023.zip",
            "Folders · 4", "Documents · 4", "Other · 1"));
        await capture("files-sorted-grouped-gallery", () => FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery));
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        await FilesReview.SortAndGroupAsync(window, FileSortKey.Name, false, FileGrouping.None, SampleFolder.LongFileName);

        // A folder and two files: the panel counts the folder and sums the
        // files alone.
        await capture("files-several-selected",
            () => FilesReview.SelectAsync(window, "Documents", "Tarifs-2026.pdf", "notes-2023.zip"));
        await capture("files-several-selected-large-rows",
            () => FilesReview.ShowDisplayAsync(window, FileListDisplay.LargeRows));
        await capture("files-several-selected-gallery",
            () => FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery));
        // A click on the empty part between the tiles clears it, the panel
        // back to its one line.
        await capture("files-deselected", () => FilesReview.TapEmptyAsync(window));

        async Task LongName(FileListDisplay display)
        {
            await FilesReview.ShowDisplayAsync(window, display);
            await window.SelectForReviewAsync(SampleFolder.LongFileName);
            await FilesReview.RequireNameToolTipAsync(window, SampleFolder.LongFileName);
        }
        await capture("files-long-name-gallery", () => LongName(FileListDisplay.Gallery));
        await capture("files-long-name-large-rows", () => LongName(FileListDisplay.LargeRows));
        await capture("files-long-name", () => LongName(FileListDisplay.List));

        await capture("files-empty-folder", async () =>
        {
            await window.OpenForReviewAsync(SampleFolder.EmptyFolderName);
            // None of the folder left may stay in the centre.
            FilesReview.RequireRowCount(window, 0);
            // The folder tree of the navigation marks the folder entered.
            string? marked = await window.FolderTreeMarkForReviewAsync();
            if (marked is null || !string.Equals(marked, window.CurrentFolderForReview, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"The folder tree marks {marked ?? "nothing"}, not the folder entered.");
        });
        await window.OpenForReviewAsync("..");
        await window.SelectForReviewAsync("notes-2023.zip");

        // The panel's two other states: hidden by the toggle (the centre
        // takes the width), and shown with nothing selected (its one line).
        await capture("details-hidden", () =>
        {
            window.SetDetailsOnForReview(false);
            return Task.CompletedTask;
        });
        await capture("details-nothing-selected", async () =>
        {
            window.SetDetailsOnForReview(true);
            await window.ClearSelectionForReviewAsync();
        });
        await window.SelectForReviewAsync("notes-2023.zip");

        // A Markdown file selected: its size, date and place, then the header
        // it declares (spec, Looking at files 7 and 9). No image: the walk
        // checks the order of the panel's sections.
        await window.SelectForReviewAsync(SampleFolder.MarkdownFileName);
        await FilesReview.RequireHeaderAfterDetailsAsync(window);
        await window.SelectForReviewAsync("notes-2023.zip");

        // The properties of the pane: Edit, a tag, a property of one's own.
        await WalkFoldersPropertiesAsync(window);
    }
}
