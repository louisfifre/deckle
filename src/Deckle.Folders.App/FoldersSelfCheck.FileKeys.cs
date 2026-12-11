using Deckle.Folders;
using Deckle.Folders.Views;

namespace Deckle.Folders.App;

internal static partial class FoldersSelfCheck
{
    private static async Task WalkFoldersFileKeysAsync(FoldersWindow window)
    {
        const string file = "Tarifs-2026.pdf";
        await window.SelectForReviewAsync(file);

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
            if (File.Exists(path)) File.Delete(path);
        }
    }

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
