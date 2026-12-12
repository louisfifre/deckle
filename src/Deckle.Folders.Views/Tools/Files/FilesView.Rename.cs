using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

// "Rename by date taken…" on the photos selected in the file list (spec,
// "Sorting photos" 10). The menu offers it when the selection holds a photo;
// the dialog shows the old and the new names before anything moves, and the
// photos are renamed with their sidecars, their mark and their description.
// The folder is then read again with the first renamed photo selected, and a
// photo that could not be renamed is named, with its reason, in the bar above
// the list.
internal sealed partial class FilesView
{
    private bool _renaming;

    // Raised when the dialog is on screen, for the self-check to read it.
    internal event Action<RenameByDateDialog>? RenameDialogOpened;

    internal async Task RenameByDateAsync(IReadOnlyList<FileRow> rows)
    {
        if (_renaming || _place is not { } place) return;
        PhotoFile[] photos = [.. rows.Where(IsPhoto).Select(r =>
            new PhotoFile(r.Entry.Name, r.Entry.Path, r.Entry.Size ?? 0, r.Entry.Modified))];
        if (photos.Length == 0) return;

        _renaming = true;
        string folder = place.Path;
        string moduleDirectory = _moduleDirectory;
        ItemDescriptionStore descriptions = _descriptions?.StoreOf(folder) ?? new ItemDescriptionStore(moduleDirectory, folder);
        try
        {
            IReadOnlyList<RenameResult>? results = await RenameByDateDialog.RunAsync(XamlRoot, folder, photos, RenameDialogOpened,
                // The marks' queue serializes the store with every other use of it.
                plan => _marks.Run(() => PhotoRenamer.Execute(plan, FoldersToolCatalog.MarkStoreOf(folder), descriptions,
                    properties: FoldersToolCatalog.ItemProperties)));
            if (results is null) return;

            string? selection = results.FirstOrDefault(r => r.Status == RenameStatus.Renamed) is { } first
                ? Path.Combine(folder, first.NewName)
                : null;
            if (_place is { } shown && FolderPaths.Comparer.Equals(shown.Path, folder))
                await ShowAsync(shown, selection, CancellationToken.None);
            if (RenameByDateDialog.Failures(results) is { } failures) ShowRenameNotice(failures.Title, failures.Message);
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.PhotoRenameFailed("unexpected", ex.GetType().Name);
            if (_place is { } shown && FolderPaths.Comparer.Equals(shown.Path, folder))
                await ShowAsync(shown, null, CancellationToken.None);
            ShowRenameNotice(FoldersText.Get("Photos_Rename_Unexpected_Title"), FoldersText.Get("Photos_Rename_Unexpected_Message"));
        }
        finally
        {
            _renaming = false;
        }
    }

    // The gesture of the menu's item on these files, through the same handler,
    // with the dialog read once it is on screen and then cancelled: nothing
    // moves. Null when the dialog did not open.
    internal async Task<IReadOnlyList<(string Current, string New)>?> RenameByDateForReviewAsync(
        IReadOnlyList<string> names, TimeSpan timeout)
    {
        FileRow[] rows = [.. _rows.Where(r => names.Contains(r.Name, StringComparer.OrdinalIgnoreCase))];
        var opened = new TaskCompletionSource<RenameByDateDialog>();
        void OnOpened(RenameByDateDialog dialog) => opened.TrySetResult(dialog);
        RenameDialogOpened += OnOpened;
        try
        {
            Task running = RenameByDateAsync(rows);
            Task first = await Task.WhenAny(opened.Task, running, Task.Delay(timeout));
            if (first != opened.Task) return null;
            RenameByDateDialog shown = await opened.Task;
            IReadOnlyList<(string Current, string New)> lines = [.. shown.Lines];
            shown.Dialog.Hide();
            await running;
            return lines;
        }
        finally
        {
            RenameDialogOpened -= OnOpened;
        }
    }

    private void ShowRenameNotice(string title, string message)
    {
        ShowNotice(InfoBarSeverity.Warning, message);
        Notice.Title = title;
    }
}
