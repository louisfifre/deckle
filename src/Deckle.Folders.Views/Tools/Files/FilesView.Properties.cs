using Deckle.Core;
using Microsoft.UI.Xaml;

namespace Deckle.Folders.Views;

// A mark given in the Details pane (the properties' Edit) shows on the row
// that carries it, as one given from the menu does.
internal sealed partial class FilesView
{
    // Listens while the view is in the window: the store belongs to the process.
    private void WatchItemProperties()
    {
        Loaded += (_, _) =>
        {
            FoldersToolCatalog.ItemProperties.Changed -= OnItemPropertiesChanged;
            FoldersToolCatalog.ItemProperties.Changed += OnItemPropertiesChanged;
        };
        // Moved to another parent, the view is loaded there before it is
        // unloaded here: an Unloaded that finds it loaded keeps listening.
        Unloaded += (_, _) =>
        {
            if (!IsLoaded) FoldersToolCatalog.ItemProperties.Changed -= OnItemPropertiesChanged;
        };
    }

    // Raised on the thread that wrote; the row is read again on the UI thread,
    // after the writes the queue still holds.
    private void OnItemPropertiesChanged(string path) => DispatcherQueue.TryEnqueue(async () =>
    {
        FileRow? row = _all.FirstOrDefault(r => FolderPaths.Comparer.Equals(r.Entry.Path, path));
        if (row is null) return;
        // What the store holds of the item changed: a column or the line may show it.
        row.ForgetStored();
        if (_realized.Contains(row)) EnsureStored(row);
        // A label given or taken moves the file between sections, or in or out of a label filter.
        FolderViewOptions options = _host.ViewOptions;
        if (options.Group == FileGrouping.Property || options.RequiredLabels.Count > 0) OnBarOptionsChanged();
        if (row.Entry.IsFolder) return;
        string folder = System.IO.Path.GetDirectoryName(row.Entry.Path) ?? "";
        string name = row.Name;
        FileMark mark = await _marks.Run(() => FoldersToolCatalog.MarkStoreOf(folder).MarkOf(name));
        if (row.Mark == mark) return;
        row.Mark = mark;
        ReportMarksInView();
    });
}
