using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal sealed partial class MapView : UserControl, IFoldersToolView
{
    private readonly IFoldersToolHost _host;
    private readonly string _moduleDirectory;
    private readonly FileMarkQueue _queue;
    private readonly Dictionary<MapItemKind, CheckBox> _kindBoxes = [];
    private readonly HashSet<MapItemKind> _hiddenKinds = [];

    private CancellationTokenSource? _stop;
    private MapInventory? _map;

    private string? _selection;

    private bool _filling;

    private int _showing;

    private Dictionary<string, FileMark> _marks = [];

    public MapView(IFoldersToolHost host, IFileLauncher launcher, IRecycleBin bin, string moduleDirectory, FileMarkQueue queue)
    {
        _host = host;
        _launcher = launcher;
        _bin = bin;
        _moduleDirectory = moduleDirectory;
        _queue = queue;
        InitializeComponent();
        MapReview.Register(host, this);
        AddHandler(TappedEvent, new TappedEventHandler(OnViewTapped), true);
        Root.Children.Remove(Toolbar);

        ShowButton.Content = FoldersText.Get("Map_Show");
        AutomationProperties.SetName(Filters, FoldersText.Get("MapFilters_Group"));
        ToolTipService.SetToolTip(TokensHeader, FoldersText.Get("Map_TokensHint"));
        EmptyGlyph.Glyph = FoldersGlyphs.MapTool;
        StopButton.Content = FoldersText.Get("Map_Stop");
        foreach (MapItemKind kind in MapInventory.KindsLookedFor)
        {
            var box = new CheckBox { Content = MapKindText.Plural(kind), IsChecked = true, MinWidth = 0, Tag = kind };
            box.Click += OnFilterClick;
            _kindBoxes[kind] = box;
            Filters.Children.Add(box);
        }
    }

    FrameworkElement IFoldersToolView.Content => this;

    public async Task ShowAsync(FolderPlace place, string? selection, CancellationToken cancellation)
    {
        int call = ++_showing;
        _host.SetBarCommands(Toolbar);
        _host.LockView(FoldersText.Get("ContentBar_View_Locked_Map"));
        if (_shownFolder is null || !FolderPaths.Comparer.Equals(_shownFolder, place.Path))
            ClearForOtherFolder();
        if (Rows.Visibility != Visibility.Visible) Reading.Begin(FileListDisplay.List, _host.ReadingShownBefore);
        Stopped.IsOpen = false;
        ReadingText.Text = FoldersText.Format("Map_Reading_Format", MapKindText.Count(0));
        ReadingLine.Visibility = Visibility.Visible;

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        _stop = stop;
        bool reading = true;
        var progress = new Progress<int>(files =>
        {
            if (reading && call == _showing) ReadingText.Text = FoldersText.Format("Map_Reading_Format", MapKindText.Count(files));
        });
        MapInventory map;
        try
        {
            map = await Task.Run(() =>
            {
                MapReview.WaitIfHeld(_host, stop.Token);
                return MapInventory.Read(place.Path, progress, stop.Token);
            });
        }
        finally
        {
            reading = false;
            if (ReferenceEquals(_stop, stop)) _stop = null;
            if (call == _showing)
            {
                Reading.End();
                ReadingLine.Visibility = Visibility.Collapsed;
            }
        }
        if (cancellation.IsCancellationRequested) return;

        Dictionary<string, FileMark> marks = await _queue.Run(() => ReadMarks(map, _moduleDirectory));
        if (cancellation.IsCancellationRequested) return;

        _marks = marks;
        _map = map;
        _host.RememberMap(map);
        _shownFolder = place.Path;
        _place = place;
        _selection = selection;
        EmptyTitle.Text = FoldersText.Format("Map_Empty_Format", place.Name);
        Show();
    }

    private string? _shownFolder;

    private static Dictionary<string, FileMark> ReadMarks(MapInventory map, string moduleDirectory)
    {
        var stores = new Dictionary<string, FileMarkStore>(FolderPaths.Comparer);
        var marks = new Dictionary<string, FileMark>();
        foreach (MapItem item in map.Items)
        {
            string folder = System.IO.Path.GetDirectoryName(item.Path) ?? map.Folder;
            if (!stores.TryGetValue(folder, out FileMarkStore? store)) stores[folder] = store = FoldersToolCatalog.MarkStoreOf(folder);
            FileMark mark = store.MarkOf(System.IO.Path.GetFileName(item.Path));
            if (mark != FileMark.None) marks[item.Id] = mark;
        }
        return marks;
    }

    private FolderPlace? _place;

    private FileMark MarkOf(MapItem item) => _marks.GetValueOrDefault(item.Id, FileMark.None);

    private void ClearForOtherFolder()
    {
        _shownFolder = null;
        _place = null;
        _map = null;
        _host.SetMarksInView(null, 0, null);
        _filling = true;
        try
        {
            Rows.ItemsSource = null;
        }
        finally
        {
            _filling = false;
        }
        Toolbar.Visibility = Visibility.Collapsed;
        _host.SetFilterState([], 0);
        Header.Visibility = Rows.Visibility = Visibility.Collapsed;
        EmptyState.Visibility = Visibility.Collapsed;
        Total.Visibility = Visibility.Collapsed;
        Truncated.IsOpen = false;
        Notice.IsOpen = false;
        Stopped.IsOpen = false;
        Message.Visibility = Visibility.Collapsed;
    }

    private void OnStopClick(object sender, RoutedEventArgs e) => _stop?.Cancel();

    private void Show()
    {
        if (_map is not { } map) return;

        bool listed = map.Succeeded && !map.IsEmpty;
        EmptyState.Visibility = map.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        EmptyBody.Text = MapKindText.LookedFor();
        Toolbar.Visibility = listed ? Visibility.Visible : Visibility.Collapsed;
        Header.Visibility = Rows.Visibility = listed ? Visibility.Visible : Visibility.Collapsed;

        Stopped.IsOpen = map.IsStopped;
        if (map.IsStopped)
            Stopped.Message = FoldersText.Format("Map_Stopped_Format", MapKindText.Count(map.Items.Count));

        Truncated.IsOpen = map.IsTruncated;
        if (map.IsTruncated)
            Truncated.Message = FoldersText.Format("Map_Truncated_Format", MapKindText.Count(MapLimits.Default.MaxEntries));

        var present = map.Items.Select(i => i.Kind).ToHashSet();
        foreach ((MapItemKind kind, CheckBox box) in _kindBoxes)
            box.Visibility = present.Contains(kind) ? Visibility.Visible : Visibility.Collapsed;

        FolderViewOptions options = _host.ViewOptions;
        var labels = new LabelView(map.Items.Select(i => i.Path), options, FoldersToolCatalog.Labels);
        _host.SetFilterState(MapFileFamilies.PresentIn(map.Items), MapItemArrangement.CountHidden(map.Items, MarkOf, options, labels),
            labels.Present);

        int shown = Fill(map);

        string? message = map.Failure switch
        {
            MapInventoryFailure.NotFound => FoldersText.Get("Map_NotFound"),
            MapInventoryFailure.AccessDenied => FoldersText.Get("Map_AccessDenied"),
            _ when listed && shown == 0 => FoldersText.Get("Map_NoMatch"),
            _ => null,
        };
        Message.Text = message ?? "";
        Message.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    void IFoldersToolView.ViewOptionsChanged(FolderViewOptions options) => Show();

    private int Fill(MapInventory map)
    {
        FolderViewOptions options = _host.ViewOptions;
        bool bySections = options.Group == FileGrouping.Type;
        string? labelProperty = options.Group == FileGrouping.Property ? options.GroupPropertyId : null;
        MapListFilter filter = CurrentFilter();
        var labels = new LabelView(map.Items.Select(i => i.Path), options, FoldersToolCatalog.Labels);
        IReadOnlyList<MapItem> kept = MapItemArrangement.Keep(filter.Apply(map.Items), MarkOf, options, labels);
        IReadOnlyList<MapItem> shown = MapItemArrangement.Sort(kept, options.Sort, options.Descending);
        var sharedNames = map.Items.GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        MapRow RowOf(MapItem i) => new(i, map.Neighbours(i).Count, sharedNames.Contains(i.Name), kindShown: !bySections, MarkOf(i));

        HashSet<string> keepIds = [.. SelectedRows().Select(r => r.Item.Id)];

        List<MapRow> rows;
        object source;
        List<MapRowGroup>? groups = null;
        if (bySections)
        {
            groups = [.. MapItemArrangement.Sections(shown).Select(s => new MapRowGroup(s, s.Items.Select(RowOf)))];
        }
        else if (labelProperty is not null)
        {
            groups = [.. MapItemArrangement.LabelSections(shown, labelProperty, labels).Select(s =>
                new MapRowGroup(FilesView.LabelName(s.Label, labelProperty), s.Items.Select(RowOf)))];
        }
        if (groups is not null)
        {
            rows = [.. groups.SelectMany(g => g)];
            source = new CollectionViewSource { IsSourceGrouped = true, Source = groups }.View;
            _sections = [.. groups.Select(g => (g.Title, g.Count))];
        }
        else
        {
            rows = [.. shown.Select(RowOf)];
            source = rows;
            _sections = [];
        }

        HeaderKindColumn.Width = bySections ? new GridLength(0) : MapRow.MapKindColumnWidth;
        HeaderKind.Visibility = bySections ? Visibility.Collapsed : Visibility.Visible;

        Total.Visibility = filter.AlwaysReadOnly && rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        TotalLabel.Text = FoldersText.Format("Map_Total_Format", MapKindText.Count(rows.Count));
        TotalTokens.Text = FoldersText.Format("Map_Tokens_Format", MapKindText.Count(map.EstimatedStartupTokens));
        ToolTipService.SetToolTip(Total, FoldersText.Get("Map_Total_Tip"));

        MapRow? selected;
        _filling = true;
        try
        {
            Rows.ItemsSource = source;
            List<MapRow> again = keepIds.Count > 1 ? [.. rows.Where(r => keepIds.Contains(r.Item.Id))] : [];
            selected = _selection is null ? null : rows.FirstOrDefault(r => Matches(map, r.Item, _selection));
            if (again.Count > 1)
            {
                foreach (MapRow row in again) Rows.SelectedItems.Add(row);
                selected = again.FirstOrDefault(r => r.Item.Id == _lastSelected?.Item.Id) ?? again[^1];
                _lastSelected = selected;
                ShowSelection(map);
            }
            else
            {
                Rows.SelectedItem = selected;
                if (selected is not null) Rows.ScrollIntoView(selected);

                _host.Select(_selection, selected is null ? null : DetailsOf(map, selected.Item));
            }
        }
        finally
        {
            _filling = false;
        }
        _rowCount = rows.Count;
        _rows = rows;
        ReportMarksInView();
        return rows.Count;
    }

    private void ReportMarksInView()
    {
        if (_shownFolder is not { } folder)
        {
            _host.SetMarksInView(null, 0, null);
            return;
        }
        MapItem[] files = [.. _rows.Select(r => r.Item).Where(i => i.Kind != MapItemKind.McpServer)
            .DistinctBy(i => i.Path, FolderPaths.Comparer)];
        _host.SetMarksInView(folder, files.Count(i => MarkOf(i) == FileMark.Delete),
            () => [.. files.Where(i => MarkOf(i) == FileMark.Delete)
                .Select(i => new PhotoFile(System.IO.Path.GetFileName(i.Path), i.Path, i.Size ?? 0, i.Modified))]);
    }

    internal void SetMarks(IReadOnlyList<MapItem> items, FileMark mark)
    {
        MapItem[] files = [.. items.Where(i => i.Kind != MapItemKind.McpServer)];
        if (files.Length == 0 || _map is not { } map || _host.ApplyingMarks) return;
        foreach (MapItem item in files)
        {
            foreach (MapItem same in map.Items.Where(i => FolderPaths.Comparer.Equals(i.Path, item.Path)))
            {
                if (mark == FileMark.None) _marks.Remove(same.Id);
                else _marks[same.Id] = mark;
            }
        }
        Show();

        (string Folder, string Name)[] targets = [.. files
            .Select(i => (System.IO.Path.GetDirectoryName(i.Path) ?? map.Folder, System.IO.Path.GetFileName(i.Path)))
            .Distinct()];
        _ = _queue.Run(() =>
        {
            foreach (var group in targets.GroupBy(t => t.Folder, FolderPaths.Comparer))
                FoldersToolCatalog.MarkStoreOf(group.Key).Mark([.. group.Select(t => t.Name)], mark);
        });
    }

    internal void SetMarksForReview(string path, FileMark mark)
    {
        if (_map is { } map) SetMarks([.. map.Items.Where(i => FolderPaths.Comparer.Equals(i.Path, path))], mark);
    }

    private int _rowCount;
    private List<MapRow> _rows = [];

    internal int RowCountForReview => _rowCount;

    private MapListFilter CurrentFilter() => new(AlwaysReadBox.IsChecked == true, _hiddenKinds);

    private UIElement DetailsOf(MapInventory map, MapItem item)
    {
        _graph = null;
        return _details = MapDetails.For(map, item, BuildGraphMenu, g => _graph = g);
    }

    private MapLinkGraph? _graph;

    private UIElement? _details;

    internal (string Text, string? ToolTip)? DetailsValueForReview(string label) => DetailsSheet.ValueOf(_details, label);

    internal IReadOnlyList<string> DetailsSectionsForReview() => MapDetails.SectionTitles(_details);

    private static string SelectionOf(MapInventory map, MapItem item) =>
        System.IO.Path.Combine(map.Folder, item.Id.Replace('/', System.IO.Path.DirectorySeparatorChar));

    private static bool Matches(MapInventory map, MapItem item, string selection) =>
        FolderPaths.Comparer.Equals(SelectionOf(map, item), selection)
        || (item.Kind != MapItemKind.McpServer && FolderPaths.Comparer.Equals(item.Path, selection));

    private MapRow? _lastSelected;

    private IReadOnlyList<(string Title, int Count)> _sections = [];

    private List<MapRow> SelectedRows() =>
        [.. Rows.SelectedItems.OfType<MapRow>().DistinctBy(r => r.Item.Id)];

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || _map is not { } map) return;
        if (e.AddedItems.OfType<MapRow>().LastOrDefault() is { } added) _lastSelected = added;
        ShowSelection(map);
    }

    private void ShowSelection(MapInventory map)
    {
        List<MapRow> selected = SelectedRows();
        if (_lastSelected is null || !selected.Any(r => r.Item.Id == _lastSelected.Item.Id)) _lastSelected = selected.LastOrDefault();
        if (selected.Count == 0 || _lastSelected is not { } last)
        {
            _selection = null;
            _host.Select(null, null);
            return;
        }
        _selection = SelectionOf(map, last.Item);
        if (selected.Count == 1)
        {
            _host.Select(_selection, DetailsOf(map, last.Item));
            return;
        }
        FolderEntry[] entries = [.. selected.Select(r => r.Item).DistinctBy(i => i.Path, FolderPaths.Comparer)
            .Select(i => new FolderEntry(i.Name, i.Path, false, i.Size, i.Modified))];
        UIElement panel = SelectionDetails.For(entries, map.Folder);
        _details = panel;
        _host.Select(_selection, panel);
    }

    private void OnViewTapped(object sender, TappedRoutedEventArgs e) =>
        ClearSelectionUnlessOn(e.OriginalSource as DependencyObject);

    private bool ClearSelectionUnlessOn(DependencyObject? source)
    {
        for (DependencyObject? d = source; d is not null && !ReferenceEquals(d, this); d = VisualTreeHelper.GetParent(d))
            if (d is SelectorItem or ButtonBase or ScrollBar or InfoBar) return false;
        if (Rows.SelectedItems.Count == 0) return false;
        Rows.SelectedItems.Clear();
        return true;
    }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        foreach ((MapItemKind kind, CheckBox box) in _kindBoxes)
        {
            if (box.IsChecked == true) _hiddenKinds.Remove(kind);
            else _hiddenKinds.Add(kind);
        }
        Show();
    }

    private static void Label(FrameworkElement button, string key)
    {
        string text = FoldersText.Get(key);
        ToolTipService.SetToolTip(button, text);
        AutomationProperties.SetName(button, text);
    }

    internal IReadOnlyList<long?> RowSizesForReview => [.. RowsInOrder().Select(r => r.Item.Size)];

    internal IReadOnlyList<string> RowNamesForReview => [.. RowsInOrder().Select(r => r.Item.Name)];

    private IEnumerable<MapRow> RowsInOrder() => _rows;

    internal void SetAlwaysReadOnlyForReview(bool alwaysReadOnly)
    {
        AlwaysReadBox.IsChecked = alwaysReadOnly;
        OnFilterClick(AlwaysReadBox, new RoutedEventArgs());
    }

    internal void SetKindShownForReview(MapItemKind kind, bool shown)
    {
        _kindBoxes[kind].IsChecked = shown;
        OnFilterClick(_kindBoxes[kind], new RoutedEventArgs());
    }

    internal bool ReadingShownForReview =>
        ReadingLine.Visibility == Visibility.Visible && StopButton.Visibility == Visibility.Visible;

    internal string ReadingTextForReview => ReadingText.Text;

    internal bool ReadingShapesShownForReview => Reading.IsShown && Reading.Display == FileListDisplay.List && Reading.ShapeCountForReview > 0;

    internal bool RowsShownForReview => Rows.Visibility == Visibility.Visible;

    internal bool StoppedShownForReview => Stopped.IsOpen;

    internal string StoppedMessageForReview => Stopped.Message;

    internal void StopForReview() => OnStopClick(StopButton, new RoutedEventArgs());

    internal bool SelectForReview(IReadOnlyList<string> names)
    {
        MapRow?[] rows = [.. names.Select(n => RowForReview(n))];
        if (rows.Any(r => r is null)) return false;
        Rows.SelectedItems.Clear();
        foreach (MapRow? row in rows) Rows.SelectedItems.Add(row);
        Rows.ScrollIntoView(rows[^1]);
        return true;
    }

    internal IReadOnlyList<string> SelectedNamesForReview =>
        [.. SelectedRows().OrderBy(r => _rows.IndexOf(r) is var at && at >= 0 ? at : int.MaxValue).Select(r => r.Name)];

    internal bool TapEmptyForReview() => ClearSelectionUnlessOn(Rows) && Rows.SelectedItems.Count == 0;

    internal IReadOnlyList<(string Title, int Count)> SectionsForReview => _sections;
}
