using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// The bar's View in Media (spec, "Moving among folders" 5 and 7): the gallery
// of tiles is today's gallery; the list and the large rows show the same photos
// and videos as rows, the file tool's own (FileRowTemplates, one template for
// both tools), with the properties the person chose for each view
// (ViewProperties, kept for every folder and every mode). The marks, the menus,
// the selection, the large view and its strip work from a row as from a tile.
//
// One display holds the items at a time, as the file tool's does: the others
// have no items source, so only the shown one realizes containers. The
// selection goes from one display to the next with the person's view.
internal sealed partial class PhotosView
{
    // The gallery until the bar says otherwise: Media's own first view.
    private FileListDisplay _display = FileListDisplay.Gallery;

    // The photos by path, for the row a display of rows hands back.
    private Dictionary<string, PhotoTile> _byPath = new(FolderPaths.Comparer);

    // The bar's View as it stood before Media took the gallery, when the person
    // had not chosen one: given back when Media is left, so the file tool, which
    // starts on the list, keeps its own.
    private FileListDisplay? _barBefore;

    internal FileListDisplay Display => _display;

    private ListViewBase Shown => _display switch
    {
        FileListDisplay.List => MediaRows,
        FileListDisplay.LargeRows => MediaLargeRows,
        _ => Gallery,
    };

    private FrameworkElement ShownHost => _display == FileListDisplay.Gallery ? Gallery : RowsHost;

    // The display the bar asks for. Until the person has chosen a View, the bar
    // starts on the list, and Media keeps the gallery it always showed and says
    // so in the bar; choosing a View, in any mode, is followed here.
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

    // The same folder in another display: the photos move to its control with
    // their whole selection, scrolled to the last one, and the panel is left as
    // it is, since what is selected has not changed.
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
            // A photo seen large keeps the place; the display shows when it is left.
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

    // ── The selection and the containers, whichever display holds the items ──

    // The photo a tile or a row of a display stands for.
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

    // ── The properties the person chose, as in the file tool ────────────────

    // The columns after Name that the list shows now, and the ids of the large
    // rows' line.
    private IReadOnlyList<ListColumn> _columns = [];
    private IReadOnlyList<string> _largeIds = [];
    private IReadOnlyList<string> _listIds = [ViewPropertyId.Name];

    // The rows a display has realized a container for.
    private readonly HashSet<FileRow> _realized = [];

    public IReadOnlyList<ListColumn> ColumnsNow => _columns;

    // Listens while the view is in the window: the choice belongs to the process.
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

    // Reads the choice again and brings the headings, the cells and the lines
    // to it; a choice that is the one shown changes nothing.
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

    // A right click, the menu key or Shift+F10 on the headings: the menu that
    // lists every property, as in the file tool.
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

    // ── Pictures and cells, when a container is realized ──────────────────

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
