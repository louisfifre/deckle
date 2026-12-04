using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The self-check's walk of the properties the list and the large rows show
// (spec, "Looking at files" 1 to 3), called from WalkFoldersAsync once the
// file tool's selection states are done, in the sample's root, in the list.
// The list starts with Name alone (the images before this one show it). Size
// is added through the handler the headings' menu toggles call, then Date
// modified and Type: the headings and a row's cells are read as drawn, the
// menu's toggles are read with their ticks, and the file that keeps the choice
// is read again. Sizes keeps its own Size and Share columns and adds the
// chosen ones. Name cannot be taken off. In the large rows the Properties
// submenu of the bar's View menu is offered, the row's line is read as drawn
// (Type alone, then with the date), and the submenu is not offered in the
// list. The walk ends with both views at their defaults, as it found them.
internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersViewPropertiesAsync(FoldersWindow window, Func<string, Func<Task>?, Task> capture)
    {
        const string file = "notes-2023.zip";
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        FilesReview.RequireListHeadings(window);
        FilesReview.RequireColumnsMenu(window);
        FilesReview.RequireLargeRowsMenu(window, offered: false);

        // Name cannot be taken off.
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

        // Sizes' own Size and Share first, once, then the chosen ones.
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

        // The large rows: the line under the name, from the bar's View menu.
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

        // Both views back to their defaults.
        await FilesReview.ChooseLargeRowsPropertyAsync(window, ViewPropertyId.Modified, false);
        await FilesReview.ChooseLargeRowsPropertyAsync(window, ViewPropertyId.Size, true);
        await FilesReview.RequireLargeRowsLineAsync(window, file, ViewPropertyId.Type, ViewPropertyId.Size);
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        FilesReview.RequireLargeRowsMenu(window, offered: false);
        await FilesReview.ChooseListPropertyAsync(window, ViewPropertyId.Modified, false, ViewPropertyId.Size);
        await FilesReview.ChooseListPropertyAsync(window, ViewPropertyId.Size, false);
    }
}
