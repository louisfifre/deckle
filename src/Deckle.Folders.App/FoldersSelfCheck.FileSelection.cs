using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersApplySummaryAsync(FoldersWindow window, string tool, int files, long? bytes)
    {
        (bool shown, string text) = window.ApplyButtonForReview();
        RequireBar(shown, $"The bar did not offer \"Apply marks…\" in {tool} with files marked Delete.");
        RequireBar(text == "Apply marks…", $"The bar's apply button read \"{text}\", not \"Apply marks…\".");
        ApplySummaryReview summary = await window.OpenApplySummaryForReviewAsync()
            ?? throw new InvalidOperationException($"The summary of the marks did not open in {tool}.");
        try
        {
            RequireBar(summary.Files == files, $"The summary counted {summary.Files} files in {tool}, not {files}.");
            if (bytes is { } expected)
                RequireBar(summary.Bytes == expected, $"The summary weighed {summary.Bytes} bytes in {tool}, not {expected}.");
            RequireBar(summary.Title.StartsWith(files.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal),
                $"The summary's title read \"{summary.Title}\" and does not start with the count {files}.");
            RequireBar(summary.ConfirmText.Contains("Recycle Bin", StringComparison.Ordinal) && summary.CancelText == "Cancel",
                $"The summary's buttons read \"{summary.ConfirmText}\" and \"{summary.CancelText}\".");
        }
        finally
        {
            window.CloseApplySummaryForReview();
            await Task.Delay(300);
        }
    }

    private static async Task WalkFoldersFileSelectionAsync(
        FoldersWindow window, Func<string, Func<Task>?, Task> capture)
    {
        await FilesReview.SingleClickOpensAsync(window, "Documents");
        await window.OpenForReviewAsync("..");
        await window.SelectForReviewAsync("notes-2023.zip");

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

        await WalkFoldersApplySummaryAsync(window, "Files", 1,
            new FileInfo(Path.Combine(window.CurrentFolderForReview ?? "", marked)).Length);
        await FilesReview.MarkAsync(window, marked, FileMark.None);
        (bool offered, _) = window.ApplyButtonForReview();
        RequireBar(!offered, "\"Apply marks…\" stayed in the bar with no file marked Delete in Files.");

        await WalkFoldersFileKeysAsync(window);

        await capture("files-sorted-grouped", () => FilesReview.SortAndGroupAsync(
            window, FileSortKey.Size, true, FileGrouping.Type, "Tarifs-2026.pdf",
            "Folders · 4", "Documents · 4", "Other · 1"));
        await capture("files-sorted-grouped-gallery", () => FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery));
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        await FilesReview.SortAndGroupAsync(window, FileSortKey.Name, false, FileGrouping.None, SampleFolder.LongFileName);

        await capture("files-several-selected",
            () => FilesReview.SelectAsync(window, "Documents", "Tarifs-2026.pdf", "notes-2023.zip"));
        await capture("files-several-selected-large-rows",
            () => FilesReview.ShowDisplayAsync(window, FileListDisplay.LargeRows));
        await capture("files-several-selected-gallery",
            () => FilesReview.ShowDisplayAsync(window, FileListDisplay.Gallery));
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
            string entered = Path.Combine(window.CurrentFolderForReview ?? "", SampleFolder.EmptyFolderName);
            await window.OpenForReviewAsync(SampleFolder.EmptyFolderName);
            FilesReview.RequireRowCount(window, 0);
            bool paneWasOpen = window.PaneOpenForReview;
            if (!paneWasOpen)
            {
                window.SetPaneOpenForReview(true);
                await Task.Delay(300);
            }
            try
            {
                string? marked = await window.FolderTreeMarkForReviewAsync();
                if (marked is null || !string.Equals(marked, entered, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"The folder tree marks {marked ?? "nothing"}, not the folder entered.");
            }
            finally
            {
                if (!paneWasOpen) window.SetPaneOpenForReview(false);
            }
        });
        await window.OpenForReviewAsync("..");
        await window.SelectForReviewAsync("notes-2023.zip");
        await WalkFoldersFolderTreeAsync(window, window.CurrentFolderForReview ?? "");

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

        await window.SelectForReviewAsync(SampleFolder.MarkdownFileName);
        await FilesReview.RequireHeaderAfterDetailsAsync(window);
        await window.SelectForReviewAsync("notes-2023.zip");

        await WalkFoldersPropertiesAsync(window);
    }
}
