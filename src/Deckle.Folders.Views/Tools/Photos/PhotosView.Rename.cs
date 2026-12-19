using Deckle.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed partial class PhotosView
{
    internal event Action<RenameByDateDialog>? RenameDialogOpened;

    internal async Task RenameByDateAsync(IReadOnlyList<PhotoTile> tiles)
    {
        if (_host.ApplyingMarks || _renaming || _place is not { } place || _store is not { } store || tiles.Count == 0) return;
        PhotoFile[] photos = [.. tiles.Select(t => t.Photo)];

        _renaming = true;
        string folder = place.Path;
        ItemDescriptionStore descriptions = _descriptions?.StoreOf(folder) ?? new ItemDescriptionStore(_moduleDirectory, folder);
        try
        {
            IReadOnlyList<RenameResult>? results = await RenameByDateDialog.RunAsync(XamlRoot, folder, photos, RenameDialogOpened,
                plan => _queue.Run(() => PhotoRenamer.Execute(plan, store, descriptions,
                    properties: FoldersToolCatalog.ItemProperties)));
            if (results is null) return;

            string? selection = results.FirstOrDefault(r => r.Status == RenameStatus.Renamed) is { } first
                ? Path.Combine(folder, first.NewName)
                : null;
            if (_place is { } shown && FolderPaths.Comparer.Equals(shown.Path, folder))
                await ShowAsync(shown, selection, CancellationToken.None);
            if (RenameByDateDialog.Failures(results) is { } failures) TellRename(failures.Title, failures.Message);
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.PhotoRenameFailed("unexpected", ExceptionTypeName.Of(ex));
            if (_place is { } shown && FolderPaths.Comparer.Equals(shown.Path, folder))
                await ShowAsync(shown, null, CancellationToken.None);
            TellRename(FoldersText.Get("Photos_Rename_Unexpected_Title"), FoldersText.Get("Photos_Rename_Unexpected_Message"));
        }
        finally
        {
            _renaming = false;
        }
    }

    internal async Task<IReadOnlyList<(string Current, string New)>?> RenameByDateForReviewAsync(
        IReadOnlyList<string> names, TimeSpan timeout)
    {
        PhotoTile[] tiles = [.. _tiles.Where(t => names.Contains(t.Name, StringComparer.OrdinalIgnoreCase))];
        var opened = new TaskCompletionSource<RenameByDateDialog>();
        void OnOpened(RenameByDateDialog dialog) => opened.TrySetResult(dialog);
        RenameDialogOpened += OnOpened;
        try
        {
            Task running = RenameByDateAsync(tiles);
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

    private void TellRename(string title, string message)
    {
        Tell(InfoBarSeverity.Warning, message);
        ApplyResult.Title = title;
    }
}
