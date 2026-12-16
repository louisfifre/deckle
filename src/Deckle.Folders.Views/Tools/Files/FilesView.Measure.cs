using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed partial class FilesView
{
    private bool _measuring;

    private readonly Dictionary<string, FileRow> _folderRows = new(FolderPaths.Comparer);

    private long? _sharesOf;

    internal void EnableMeasure()
    {
        _measuring = true;
        SyncViewProperties();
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

    internal bool SelectPath(string path)
    {
        FileRow? row = _rows.FirstOrDefault(r => FolderPaths.Comparer.Equals(r.Entry.Path, path));
        if (row is null) return false;
        ListViewBase items = ItemsOf(Display);
        items.SelectedItem = row;
        items.ScrollIntoView(row);
        return true;
    }

    internal void SayNotice(InfoBarSeverity severity, string? message)
    {
        if (message is null) Notice.IsOpen = false;
        else ShowNotice(severity, message);
    }
}
