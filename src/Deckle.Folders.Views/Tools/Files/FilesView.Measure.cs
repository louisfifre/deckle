using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

// What Sizes asks of the list it hosts: two cells more on each row, the size
// of every folder as the measure reaches it, and the share of the total once
// that is known. The file tool never calls any of it, so its rows and its
// columns stay as they were.
//
// Values arrive in batches: Sizes calls ApplyMeasure on its tick with the
// partial report, and a row whose value is the one it holds does nothing, so
// a tick touches the folders the measure reached since the last one and no
// other row. A row changes only its own cells: no row moves, nothing is
// replaced, so the pointer and the scroll position stay where they are.
internal sealed partial class FilesView
{
    private bool _measuring;

    // The folders' rows by path, to hand each its measured size.
    private readonly Dictionary<string, FileRow> _folderRows = new(FolderPaths.Comparer);

    // The total the shares were last computed against; null until it is known.
    private long? _sharesOf;

    // Turns the share column on. Called once, right after the view is built.
    internal void EnableMeasure()
    {
        _measuring = true;
        HeaderShare.Visibility = Visibility.Visible;
    }

    private void StartMeasuringRows()
    {
        _folderRows.Clear();
        _sharesOf = null;
        if (!_measuring) return;
        foreach (FileRow row in _all)
        {
            row.StartMeasuring();
            if (row.Entry.IsFolder) _folderRows[row.Entry.Path] = row;
        }
    }

    // Hands the rows what a report holds: each folder's size and warning, and,
    // once the total is known (the measure ended or was stopped), every row's
    // share of it. A folder not measured keeps its grey shapes.
    internal void ApplyMeasure(IReadOnlyList<FolderSizeRow> folders, long total, bool totalKnown, Func<long, string> unreadable)
    {
        foreach (FolderSizeRow folder in folders)
        {
            if (_folderRows.TryGetValue(folder.Path, out FileRow? row))
                row.SetBytes(folder.Bytes, folder.UnreadableFolders == 0 ? "" : unreadable(folder.UnreadableFolders));
        }
        if (!totalKnown || _sharesOf == total) return;
        _sharesOf = total;
        foreach (FileRow row in _all)
            row.SetShare(row.Bytes is long bytes ? total <= 0 ? 0 : Math.Min(1.0, (double)bytes / total) : null);
    }

    // The measure is over: the folders' sizes become the ones the sort by
    // size reads, and the list is sorted once (not on each value that came,
    // which would have the rows run about under the pointer).
    internal void FinishMeasure()
    {
        bool changed = false;
        foreach (FileRow row in _all)
        {
            if (!row.Entry.IsFolder || row.SortBytes == row.Bytes) continue;
            row.SortBytes = row.Bytes;
            changed = true;
        }
        if (changed && _host.ViewOptions.Sort == FileSortKey.Size) OnBarOptionsChanged();
    }

    // Selects the row of that path and brings it into view; false when the
    // folder does not list it.
    internal bool SelectPath(string path)
    {
        FileRow? row = _rows.FirstOrDefault(r => FolderPaths.Comparer.Equals(r.Entry.Path, path));
        if (row is null) return false;
        ListViewBase items = ItemsOf(Display);
        items.SelectedItem = row;
        items.ScrollIntoView(row);
        return true;
    }

    // A sentence above the list in the bar that says what Windows did not do;
    // null takes it down.
    internal void SayNotice(InfoBarSeverity severity, string? message)
    {
        if (message is null) Notice.IsOpen = false;
        else ShowNotice(severity, message);
    }
}
