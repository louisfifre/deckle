using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed partial class FilesView
{
    public void ShowRowMenu(FrameworkElement anchor, FileRow row) => BuildMenu(row).ShowAt(anchor);

    private void OnRowMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: FileRow row } anchor) ShowRowMenu(anchor, row);
    }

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

    internal void SetMarks(IReadOnlyList<FileRow> rows, FileMark mark)
    {
        FileRow[] files = [.. rows.Where(r => !r.Entry.IsFolder)];
        if (files.Length == 0 || _place is not { } place || _host.ApplyingMarks) return;
        foreach (FileRow row in files) row.Mark = mark;
        ReportMarksInView();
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
            if (store.SaveFailed) DispatcherQueue.TryEnqueue(ShowMarksNotSaved);
        });
        _photoDetails?.Refresh();
    }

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

    private bool MarkByKey(IReadOnlyList<FileRow> selected, FileMark mark)
    {
        FileRow[] files = [.. selected.Where(r => !r.Entry.IsFolder)];
        if (files.Length == 0) return false;
        SetMarks(files, files.All(r => r.Mark == mark) ? FileMark.None : mark);
        return true;
    }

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
