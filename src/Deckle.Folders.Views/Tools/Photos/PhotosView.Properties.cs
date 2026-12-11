using Deckle.Core;
using Microsoft.UI.Xaml;

namespace Deckle.Folders.Views;

internal sealed partial class PhotosView
{
    private void WatchItemProperties()
    {
        Loaded += (_, _) =>
        {
            FoldersToolCatalog.ItemProperties.Changed -= OnItemPropertiesChanged;
            FoldersToolCatalog.ItemProperties.Changed += OnItemPropertiesChanged;
        };
        Unloaded += (_, _) => FoldersToolCatalog.ItemProperties.Changed -= OnItemPropertiesChanged;
    }

    private void OnItemPropertiesChanged(string path) => DispatcherQueue.TryEnqueue(async () =>
    {
        PhotoTile? tile = _all.FirstOrDefault(t => FolderPaths.Comparer.Equals(t.Photo.Path, path));
        if (tile is null) return;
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
        if (markChanged && (options.Group == FileGrouping.Mark || options.HiddenMarks.Count > 0)
            || options.Group == FileGrouping.Property || options.RequiredLabels.Count > 0) Rearrange();
    });
}
