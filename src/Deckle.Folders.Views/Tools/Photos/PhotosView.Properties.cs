using Deckle.Core;
using Microsoft.UI.Xaml;

namespace Deckle.Folders.Views;

// A mark or a label given in the Details pane's properties group (Edit) shows
// on the tile that carries it, as one given by key or menu does.
internal sealed partial class PhotosView
{
    // Listens while the view is in the window: the store belongs to the process.
    private void WatchItemProperties()
    {
        Loaded += (_, _) =>
        {
            FoldersToolCatalog.ItemProperties.Changed -= OnItemPropertiesChanged;
            FoldersToolCatalog.ItemProperties.Changed += OnItemPropertiesChanged;
        };
        Unloaded += (_, _) => FoldersToolCatalog.ItemProperties.Changed -= OnItemPropertiesChanged;
    }

    // Raised on the thread that wrote; the tile is read again on the UI
    // thread, after the writes the queue still holds.
    private void OnItemPropertiesChanged(string path) => DispatcherQueue.TryEnqueue(async () =>
    {
        PhotoTile? tile = _all.FirstOrDefault(t => FolderPaths.Comparer.Equals(t.Photo.Path, path));
        if (tile is null) return;
        // What the store holds of the item changed: a column or the line may show it.
        if (tile.HasRow)
        {
            tile.Row.ForgetStored();
            if (_realized.Contains(tile.Row)) EnsureStored(tile.Row);
        }
        string folder = System.IO.Path.GetDirectoryName(path) ?? "";
        string name = tile.Name;
        FileMark mark = await _queue.Run(() => FoldersToolCatalog.MarkStoreOf(folder).MarkOf(name));
        FolderViewOptions options = _host.ViewOptions;
        bool markChanged = tile.Mark != mark;
        if (markChanged)
        {
            tile.Mark = mark;
            ShowSelectionMark();
            ShowCounts();
        }
        // A mark or a label may move the photo between sections or out of a filter.
        if (markChanged && (options.Group == FileGrouping.Mark || options.HiddenMarks.Count > 0)
            || options.Group == FileGrouping.Property || options.RequiredLabels.Count > 0) Rearrange();
    });
}
