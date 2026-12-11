using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal sealed partial class PhotosView
{
    private FileListDisplay _display = FileListDisplay.Gallery;

    private Dictionary<string, PhotoTile> _byPath = new(FolderPaths.Comparer);

    private FileListDisplay? _barBefore;

    internal FileListDisplay Display => _display;

    private ListViewBase Shown => _display switch
    {
        FileListDisplay.List => MediaRows,
        FileListDisplay.LargeRows => MediaLargeRows,
        _ => Gallery,
    };

    private FrameworkElement ShownHost => _display == FileListDisplay.Gallery ? Gallery : RowsHost;

    private void FollowBar()
    {
        FileListDisplay wanted = _host.Display;
        if (!_host.DisplayChosenByPerson)
        {
            if (wanted != FileListDisplay.Gallery) _barBefore ??= wanted;
            wanted = FileListDisplay.Gallery;
        }
        ShowDisplay(wanted);
    }

    void IFoldersToolView.Left()
    {
        if (_barBefore is { } before && !_host.DisplayChosenByPerson) _host.SetDisplayShown(before);
        _barBefore = null;
    }

    internal void ShowDisplay(FileListDisplay display)
    {
        _host.SetDisplayShown(display);
        if (display == _display) return;

        List<PhotoTile> selected = [.. SelectedTiles()];
        FrameworkElement hostBefore = ShownHost;
        ListViewBase before = Shown;
        foreach (FileRow row in _realized.ToArray()) row.Release(_display);
        _realized.Clear();

        _filling = true;
        try
        {
            before.ItemsSource = null;
            hostBefore.Visibility = Visibility.Collapsed;
            _display = display;
            RowsHeader.Visibility = display == FileListDisplay.List ? Visibility.Visible : Visibility.Collapsed;
            MediaRows.Visibility = display == FileListDisplay.List ? Visibility.Visible : Visibility.Collapsed;
            MediaLargeRows.Visibility = display == FileListDisplay.LargeRows ? Visibility.Visible : Visibility.Collapsed;
            ShownHost.Visibility = _largeTile is null ? Visibility.Visible : Visibility.Collapsed;
            ApplyArrangement();
            foreach (PhotoTile tile in selected.Where(_tiles.Contains)) AddToSelection(tile);
            if (selected.Count > 0 && _tiles.Contains(selected[^1])) ScrollTo(selected[^1]);
        }
        finally
        {
            _filling = false;
        }
    }

    private PhotoTile? TileOf(object? item) => item switch
    {
        PhotoTile tile => tile,
        FileRow row => _byPath.GetValueOrDefault(row.Entry.Path),
        _ => null,
    };

    private object ItemOf(PhotoTile tile) => _display == FileListDisplay.Gallery ? tile : tile.Row;

    private void SelectOnly(PhotoTile tile) => Shown.SelectedItem = ItemOf(tile);

    private void AddToSelection(PhotoTile tile) => Shown.SelectedItems.Add(ItemOf(tile));

    private void ScrollTo(PhotoTile tile) => Shown.ScrollIntoView(ItemOf(tile));

    private DependencyObject? ContainerOf(PhotoTile tile) => Shown.ContainerFromItem(ItemOf(tile));

    private IReadOnlyList<ListColumn> _columns = [];
    private IReadOnlyList<string> _largeIds = [];
    private IReadOnlyList<string> _listIds = [ViewPropertyId.Name];

    private readonly HashSet<FileRow> _realized = [];

    public IReadOnlyList<ListColumn> ColumnsNow => _columns;

    private void WatchViewProperties()
    {
        Loaded += (_, _) =>
        {
            FoldersToolCatalog.ViewProperties.Changed -= OnViewPropertiesChanged;
            FoldersToolCatalog.ViewProperties.Changed += OnViewPropertiesChanged;
            SyncViewProperties();
        };
        Unloaded += (_, _) => FoldersToolCatalog.ViewProperties.Changed -= OnViewPropertiesChanged;
    }

    private void OnViewPropertiesChanged(PropertyView view) => DispatcherQueue.TryEnqueue(SyncViewProperties);

    internal void SyncViewProperties()
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        HashSet<string> offered = [.. ViewProperties.Offered(FoldersToolCatalog.ItemProperties)];
        string[] list = [.. choice.Of(PropertyView.List).Where(i => i == ViewPropertyId.Name || offered.Contains(i))];
        string[] large = [.. choice.Of(PropertyView.LargeRows).Where(offered.Contains)];

        IReadOnlyList<ListColumn> columns = ListColumn.For(list, measuring: false);
        bool columnsChanged = !columns.SequenceEqual(_columns);
        bool largeChanged = !large.SequenceEqual(_largeIds);
        _listIds = list;
        if (columnsChanged)
        {
            _columns = columns;
            ListColumn.BuildHeadings(RowsHeaderCells, _columns);
            foreach (FileListCells cells in Descendants<FileListCells>(MediaRows)) cells.Show(_columns, cells.Row);
        }
        if (largeChanged)
        {
            _largeIds = large;
            foreach (PhotoTile tile in _all.Where(t => t.HasRow)) tile.Row.SetLineProperties(_largeIds);
        }
        if (columnsChanged || largeChanged) foreach (FileRow row in _realized.ToArray()) EnsureStored(row);
    }

    private bool ShowsStoredProperty() => _display switch
    {
        FileListDisplay.List => _listIds.Any(FileRowStored.IsStoredProperty),
        FileListDisplay.LargeRows => _largeIds.Any(FileRowStored.IsStoredProperty),
        _ => false,
    };

    private void EnsureStored(FileRow row)
    {
        if (ShowsStoredProperty()) FileRowStored.Ensure(row);
    }

    private void OnRowsHeaderContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        MenuFlyout menu = ListColumn.BuildMenu(ChooseListProperty);
        if (e.TryGetPosition(sender, out Windows.Foundation.Point position))
            menu.ShowAt(sender, new FlyoutShowOptions { Position = position });
        else
            menu.ShowAt((FrameworkElement)sender);
        e.Handled = true;
    }

    private void ChooseListProperty(string id, bool shown)
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        if (shown) choice.Add(PropertyView.List, id);
        else choice.Remove(PropertyView.List, id);
        SyncViewProperties();
    }

    private const double ListIconCell = 16;
    private const double LargeIconCell = 32;

    private void OnRowContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is not FileRow row) return;
        FileListDisplay display = ReferenceEquals(sender, MediaRows) ? FileListDisplay.List : FileListDisplay.LargeRows;
        if (args.InRecycleQueue)
        {
            row.Release(display);
            _realized.Remove(row);
            return;
        }
        _realized.Add(row);
        if (display == FileListDisplay.List && args.ItemContainer.ContentTemplateRoot is DependencyObject root
            && Descendants<FileListCells>(root).FirstOrDefault() is { } cells)
        {
            cells.Show(_columns, row);
        }
        EnsureStored(row);
        double cell = display == FileListDisplay.LargeRows ? LargeIconCell : ListIconCell;
        _ = row.LoadAsync(_host.Icons, display, PixelSize(cell), PixelSize(cell));
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) yield return found;
            foreach (T inner in Descendants<T>(child)) yield return inner;
        }
    }
}
