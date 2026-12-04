using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Deckle.Core;

namespace Deckle.Folders.Views;

// The menu of an item of the file tool and the marks it gives (spec, "Moving
// among folders" 10, "Looking at files" 6, "Marking files to keep or
// delete"). One menu (ItemMenu) comes from the right click, the menu key,
// Shift+F10, a press and hold, and the button of three dots of the row.
//
// Open, Show in File Explorer and Move to the Recycle Bin act on the item the
// menu was asked on. A mark goes to every file selected, folders skipped; an
// item asked on that is not in the selection is selected alone first, as File
// Explorer does, so the menu never acts on what the person cannot see chosen.
//
// A mark is kept by the module's store, off the UI thread and in order
// (FileMarkQueue), and changes nothing on the disk next to the file.
internal sealed partial class FilesView
{
    // The button of three dots of a row (FileRowTemplates asks its owner).
    public void ShowRowMenu(FrameworkElement anchor, FileRow row) => BuildMenu(row).ShowAt(anchor);

    private void OnRowMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FileRow row } anchor) ShowRowMenu(anchor, row);
    }

    // Right click, menu key, Shift+F10 and press and hold all come here. A
    // pointer gives its position; the keyboard does not, and the menu opens on
    // the focused row.
    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is not FileRow row) return;
        MenuFlyout menu = BuildMenu(row);
        if (e.TryGetPosition(sender, out Windows.Foundation.Point position))
            menu.ShowAt((FrameworkElement)sender, new FlyoutShowOptions { Position = position });
        else if (ItemsOf(Display).ContainerFromItem(row) is FrameworkElement container)
            menu.ShowAt(container);
        else
            menu.ShowAt((FrameworkElement)sender);
        e.Handled = true;
    }

    internal MenuFlyout BuildMenu(FileRow row)
    {
        ListViewBase items = ItemsOf(Display);
        if (!SelectedRows().Contains(row)) items.SelectedItem = row;
        FileRow[] files = [.. SelectedRows().Where(r => !r.Entry.IsFolder)];
        return ItemMenu.Build(new ItemMenuCommands(
            IsFile: !row.Entry.IsFolder,
            CanClear: files.Any(r => r.Mark != FileMark.None),
            Open: () => Activate(row),
            ShowInFolder: () => _ = ShowInFolderAsync(row),
            Recycle: () => _ = RecycleAsync(row),
            Mark: mark => SetMarks(files, mark),
            RenameByDate: files.Any(IsPhoto) ? () => _ = RenameByDateAsync(files) : null));
    }

    // The marks of every file of the selection when the menu was asked on a
    // file, set through the one command the menu calls. Folders carry none and
    // are skipped. The rows, and the panel of a photo shown, change at once and
    // the store follows.
    internal void SetMarks(IReadOnlyList<FileRow> rows, FileMark mark)
    {
        FileRow[] files = [.. rows.Where(r => !r.Entry.IsFolder)];
        // While the marks are applied the plan the person confirmed must not move.
        if (files.Length == 0 || _place is not { } place || _host.ApplyingMarks) return;
        foreach (FileRow row in files) row.Mark = mark;
        ReportMarksInView();
        // A mark moves a file between sections, or out of a mark filter.
        if (_host.ViewOptions.Group == FileGrouping.Mark || _host.ViewOptions.HiddenMarks.Count > 0) OnBarOptionsChanged();
        if (_photoTile is { } tile && files.Any(r => string.Equals(r.Name, tile.Name, StringComparison.OrdinalIgnoreCase)))
        {
            tile.Mark = mark;
        }

        string folder = place.Path;
        string[] names = [.. files.Select(r => r.Name)];
        _ = _marks.Run(() =>
        {
            var store = FoldersToolCatalog.MarkStoreOf(folder);
            store.Mark(names, mark);
            // The store is the folder's shared one: SaveFailed here is
            // this write's outcome, a save that works clears it. Said in the Notice: the rows show the mark but
            // the file does not hold it.
            if (store.SaveFailed) DispatcherQueue.TryEnqueue(ShowMarksNotSaved);
        });
        // The panel's group reads the mark again, queued after the write.
        _photoDetails?.Refresh();
    }

    // Tells the window's bar whether "Apply marks…" is on offer: the files shown
    // (the filters applied) that carry a Delete mark, and how to list them when
    // the person applies. Called whenever the rows or a mark changes.
    private void ReportMarksInView()
    {
        if (_place is not { } place || _shownFolder is null)
        {
            _host.SetMarksInView(null, 0, null);
            return;
        }
        _host.SetMarksInView(place.Path, _rows.Distinct().Count(r => !r.Entry.IsFolder && r.Mark == FileMark.Delete),
            () => [.. _rows.Distinct().Where(r => !r.Entry.IsFolder)
                .Select(r => new PhotoFile(r.Name, r.Entry.Path, r.Entry.Size ?? 0, r.Entry.Modified))]);
    }

    // K, X and U on the files selected. Pressing the mark they all carry takes
    // it off, as in the photo tool. False, and the key left alone, when no
    // file is selected.
    private bool MarkByKey(IReadOnlyList<FileRow> selected, FileMark mark)
    {
        FileRow[] files = [.. selected.Where(r => !r.Entry.IsFolder)];
        if (files.Length == 0) return false;
        SetMarks(files, files.All(r => r.Mark == mark) ? FileMark.None : mark);
        return true;
    }

    // The marks of a listing, read after any write the queue still holds for
    // this folder; a folder carries none.
    private Task<FileMark[]> ReadMarksAsync(string folder, IReadOnlyList<FolderEntry> entries)
    {
        return _marks.Run(() =>
        {
            var store = FoldersToolCatalog.MarkStoreOf(folder);
            return entries.Select(e => e.IsFolder ? FileMark.None : store.MarkOf(e.Name)).ToArray();
        });
    }

    private void ShowMarksNotSaved()
    {
        ShowNotice(InfoBarSeverity.Warning, FoldersText.Get("Marks_NotSaved_Message"));
        Notice.Title = FoldersText.Get("Marks_NotSaved_Title");
    }
}
