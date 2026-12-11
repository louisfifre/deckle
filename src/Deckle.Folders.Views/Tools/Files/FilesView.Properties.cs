using Deckle.Core;
using Microsoft.UI.Xaml;

namespace Deckle.Folders.Views;

internal sealed partial class FilesView
{
    private void WatchItemProperties()
    {
        Loaded += (_, _) =>
        {
            FoldersToolCatalog.ItemProperties.Changed -= OnItemPropertiesChanged;
            FoldersToolCatalog.ItemProperties.Changed += OnItemPropertiesChanged;
        };
        Unloaded += (_, _) =>
        {
            if (!IsLoaded) FoldersToolCatalog.ItemProperties.Changed -= OnItemPropertiesChanged;
        };
    }

    private void OnItemPropertiesChanged(string path) => DispatcherQueue.TryEnqueue(async () =>
    {
        FileRow? row = _all.FirstOrDefault(r => FolderPaths.Comparer.Equals(r.Entry.Path, path));
        if (row is null) return;
        row.ForgetStored();
        if (_realized.Contains(row)) EnsureStored(row);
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
