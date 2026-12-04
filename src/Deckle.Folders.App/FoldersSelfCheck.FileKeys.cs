using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The self-check's walk of the keys and the menu entries of the file tool,
// and of the folder tree of the navigation (spec, "Moving among folders" 1, 2
// and 10; "Marking files to keep or delete" 1 to 3), called from
// WalkFoldersFileSelectionAsync in the sample's root, in the list. Each step
// runs the handler the gesture reaches. Nothing is opened nor sent to the
// Recycle Bin: the launcher is one that only records, and the Delete key is
// never pressed. It ends where it began: "notes-2023.zip" selected, the pane
// as the rail.
internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersFileKeysAsync(FoldersWindow window)
    {
        const string file = "Tarifs-2026.pdf";
        await window.SelectForReviewAsync(file);

        // K and X mark the file Keep and Delete, the same key again takes the
        // mark off, and U clears it.
        await FilesReview.PressKeyAsync(window, 'K');
        await FilesReview.RequireMarkWordAsync(window, file, FileMark.Keep);
        await FilesReview.PressKeyAsync(window, 'K');
        await FilesReview.RequireMarkWordAsync(window, file, FileMark.None);
        await FilesReview.PressKeyAsync(window, 'X');
        await FilesReview.RequireMarkWordAsync(window, file, FileMark.Delete);
        RequireBar(window.ApplyButtonForReview().Shown, "\"Apply marks…\" was not offered after X on a file.");
        await FilesReview.PressKeyAsync(window, 'U');
        await FilesReview.RequireMarkWordAsync(window, file, FileMark.None);
        RequireBar(!window.ApplyButtonForReview().Shown, "\"Apply marks…\" stayed in the bar after U cleared the mark.");

        // The entries of the item menu run as a click on them runs them: Open
        // and Show in File Explorer ask the launcher for the file, Keep and
        // Clear mark give and take the mark. Enter on a file opens it too.
        var launcher = new RecordingLauncher();
        FilesReview.UseLauncher(window, launcher);
        string path = Path.Combine(window.CurrentFolderForReview ?? "", file);
        FilesReview.InvokeMenu(window, file, "Files_Menu_Open");
        for (int waited = 0; launcher.Opened is null && waited < 2000; waited += 50) await Task.Delay(50);
        RequireBar(string.Equals(launcher.Opened, path, StringComparison.OrdinalIgnoreCase),
            $"The menu's Open asked for {launcher.Opened ?? "nothing"}, not {path}.");
        FilesReview.InvokeMenu(window, file, "Files_ShowInFolder");
        for (int waited = 0; launcher.Shown is null && waited < 2000; waited += 50) await Task.Delay(50);
        RequireBar(string.Equals(launcher.Shown, path, StringComparison.OrdinalIgnoreCase),
            $"The menu's Show in File Explorer asked for {launcher.Shown ?? "nothing"}, not {path}.");
        FilesReview.InvokeMenu(window, file, "Marks_Keep");
        await FilesReview.RequireMarkWordAsync(window, file, FileMark.Keep);
        FilesReview.InvokeMenu(window, file, "Marks_Clear");
        await FilesReview.RequireMarkWordAsync(window, file, FileMark.None);

        var entered = new RecordingLauncher();
        FilesReview.UseLauncher(window, entered);
        await window.SelectForReviewAsync(file);
        await FilesReview.PressKeyAsync(window, '\r');
        for (int waited = 0; entered.Opened is null && waited < 2000; waited += 50) await Task.Delay(50);
        RequireBar(string.Equals(entered.Opened, path, StringComparison.OrdinalIgnoreCase),
            $"Enter on the selected file asked for {entered.Opened ?? "nothing"}, not {path}.");

        // Enter on a folder enters it.
        await window.SelectForReviewAsync("Documents");
        await FilesReview.PressKeyAsync(window, '\r');
        await Task.Delay(500);
        RequireBar(window.CurrentFolderNameForReview == "Documents", "Enter on the selected folder did not open it.");
        await window.OpenForReviewAsync("..");

        await WalkFoldersDeleteKeyAsync(window, "scratch-delete-files.txt", async () =>
        {
            RequireBar(FilesReview.SelectedNames(window).SequenceEqual(["scratch-delete-files.txt"]),
                "The scratch file's row was not the one selected in Files.");
            await FilesReview.PressDeleteAsync(window, "scratch-delete-files.txt");
        });
        await window.SelectForReviewAsync("notes-2023.zip");
    }

    // The Delete key moves a file to the Recycle Bin with no question, as File
    // Explorer's does (decided; no dialog). A scratch file is written in the
    // folder the window stands in (the sample's root), its row is selected,
    // `press` sends the key through the list's key handler and requires the
    // row to leave the list; the file must then be gone from the disk. The
    // step removes nothing else: the key goes to that one row alone, and the
    // scratch file is its own.
    private static async Task WalkFoldersDeleteKeyAsync(FoldersWindow window, string name, Func<Task> press)
    {
        string folder = window.CurrentFolderForReview ?? throw new InvalidOperationException("The window stands in no folder to write the scratch file in.");
        string path = Path.Combine(folder, name);
        File.WriteAllText(path, "A scratch file the self-check sends to the Recycle Bin with the Delete key.");
        try
        {
            await window.RefreshForReviewAsync();
            await window.SelectForReviewAsync(name);
            await press();
            RequireBar(!File.Exists(path), $"The Delete key took {name} out of the list but it is still on the disk.");
        }
        finally
        {
            // Only its own scratch file, and only if the key failed to take it.
            if (File.Exists(path)) File.Delete(path);
        }
    }

    // The folder tree of the pane: a node expanded lists its sub-folders, and
    // a click on a node goes to that folder, which the tree then marks. The tree
    // shows only while the pane is open, so the pane is opened for it.
    private static async Task WalkFoldersFolderTreeAsync(FoldersWindow window, string sample)
    {
        window.SetPaneOpenForReview(true);
        try
        {
            await Task.Delay(300);
            string photos = Path.Combine(sample, "Photos");
            IReadOnlyList<string> children = await window.ExpandFolderTreeForReviewAsync(photos)
                ?? throw new InvalidOperationException("The folder tree held no node for the Photos folder.");
            string[] folders = [.. Directory.GetDirectories(photos).Select(d => Path.GetFileName(d))];
            RequireBar(folders.Length > 0 && children.Order(StringComparer.OrdinalIgnoreCase).SequenceEqual(folders.Order(StringComparer.OrdinalIgnoreCase)),
                $"Expanding Photos in the tree listed [{string.Join(", ", children)}], not its folders [{string.Join(", ", folders)}].");

            string year = Path.Combine(photos, "2026");
            RequireBar(await window.InvokeFolderTreeForReviewAsync(year), "The folder tree held no node for Photos\\2026 to click.");
            await Task.Delay(500);
            RequireBar(window.CurrentFolderNameForReview == "2026", "A click on a node of the tree did not open its folder.");
            string? marked = await window.FolderTreeMarkForReviewAsync();
            RequireBar(string.Equals(marked, year, StringComparison.OrdinalIgnoreCase), $"The tree marked {marked ?? "nothing"} after a click on Photos\\2026.");

            RequireBar(await window.InvokeFolderTreeForReviewAsync(sample), "The folder tree held no node for the added folder to click.");
            await Task.Delay(500);
            RequireBar(window.CurrentFolderNameForReview == Path.GetFileName(sample), "A click on the root node of the tree did not go back to the added folder.");
        }
        finally
        {
            window.SetPaneOpenForReview(false);
        }
        await window.SelectForReviewAsync("notes-2023.zip");
    }
}
