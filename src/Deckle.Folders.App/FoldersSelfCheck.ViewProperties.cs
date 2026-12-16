using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersViewPropertiesAsync(FoldersWindow window, Func<string, Func<Task>?, Task> capture)
    {
        const string file = "notes-2023.zip";
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        FilesReview.RequireListHeadings(window);
        FilesReview.RequireColumnsMenu(window);
        FilesReview.RequireLargeRowsMenu(window, offered: false);

        await FilesReview.ChooseListPropertyAsync(window, ViewPropertyId.Name, false);

        await capture("files-list-properties", async () =>
        {
            await FilesReview.ChooseListPropertyAsync(window, ViewPropertyId.Size, true, ViewPropertyId.Size);
            await FilesReview.RequireCellAsync(window, file, ViewPropertyId.Size);
            await FilesReview.ChooseListPropertyAsync(window, ViewPropertyId.Modified, true, ViewPropertyId.Size, ViewPropertyId.Modified);
            await FilesReview.ChooseListPropertyAsync(
                window, ViewPropertyId.Type, true, ViewPropertyId.Size, ViewPropertyId.Modified, ViewPropertyId.Type);
            await FilesReview.RequireCellAsync(window, file, ViewPropertyId.Modified);
            await FilesReview.RequireCellAsync(window, file, ViewPropertyId.Type);
        });
        FilesReview.RequireColumnsMenu(window, ViewPropertyId.Size, ViewPropertyId.Modified, ViewPropertyId.Type);
        FilesReview.RequireChoiceSaved(PropertyView.List);
        await FilesReview.ChooseListPropertyAsync(window, ViewPropertyId.Type, false, ViewPropertyId.Size, ViewPropertyId.Modified);

        await capture("sizes-list-properties", async () =>
        {
            await window.ShowToolForReviewAsync("sizes");
            await Task.Delay(500);
            string[] expected = ["Name", "Size", "Share", "Date modified"];
            string[] held = [.. SizesReview.HeadingsForReview(window)];
            if (!held.SequenceEqual(expected))
                throw new InvalidOperationException($"The sizes headings are [{string.Join(" | ", held)}], not [{string.Join(" | ", expected)}].");
        });
        await window.ShowToolForReviewAsync("files");

        await FilesReview.ShowDisplayAsync(window, FileListDisplay.LargeRows);
        FilesReview.RequireLargeRowsMenu(window, offered: true, ViewPropertyId.Type, ViewPropertyId.Size);
        await FilesReview.RequireLargeRowsLineAsync(window, file, ViewPropertyId.Type, ViewPropertyId.Size);
        await capture("files-large-rows-properties", async () =>
        {
            await FilesReview.ChooseLargeRowsPropertyAsync(window, ViewPropertyId.Size, false);
            await FilesReview.RequireLargeRowsLineAsync(window, file, ViewPropertyId.Type);
            await FilesReview.ChooseLargeRowsPropertyAsync(window, ViewPropertyId.Modified, true);
            await FilesReview.RequireLargeRowsLineAsync(window, file, ViewPropertyId.Type, ViewPropertyId.Modified);
        });
        FilesReview.RequireLargeRowsMenu(window, offered: true, ViewPropertyId.Type, ViewPropertyId.Modified);
        FilesReview.RequireChoiceSaved(PropertyView.LargeRows);

        await FilesReview.ChooseLargeRowsPropertyAsync(window, ViewPropertyId.Modified, false);
        await FilesReview.ChooseLargeRowsPropertyAsync(window, ViewPropertyId.Size, true);
        await FilesReview.RequireLargeRowsLineAsync(window, file, ViewPropertyId.Type, ViewPropertyId.Size);
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        FilesReview.RequireLargeRowsMenu(window, offered: false);
        await FilesReview.ChooseListPropertyAsync(window, ViewPropertyId.Modified, false, ViewPropertyId.Size);
        await FilesReview.ChooseListPropertyAsync(window, ViewPropertyId.Size, false);
    }
}
