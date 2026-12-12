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

// The map's centre: what can be used in the folder, as a details list shown
// flat (board 12.8b) or by sections (12.8a), the spec's Open 11 drawing both.
// Flat is the default: Louis's one reaction, "avec l'option là, c'est top",
// points at the boxes per kind, and the board of the "always read" filter
// (12.8c) is drawn flat. Flat, the kinds are told apart by their glyph and the
// Type column; by sections, by a title per kind. The same filters and the same
// total serve both: only the order of the rows and the Type column change.
// Which one is the bar's Group: by type is the sections, none is flat; its
// sort and its filters by file type and by mark apply to the rows too.
//
// A click selects a row and opens the panel (spec, Behaviours); a
// double-click or Enter opens the item's file in its default application, as
// the file tool opens a file (MapView.Open.cs). The boxes
// filter the rows already read; ticking one never walks the disk again.
internal sealed partial class MapView : UserControl, IFoldersToolView
{
    private readonly IFoldersToolHost _host;
    private readonly string _moduleDirectory;
    private readonly FileMarkQueue _queue;
    private readonly Dictionary<MapItemKind, CheckBox> _kindBoxes = [];
    private readonly HashSet<MapItemKind> _hiddenKinds = [];

    // Stops the reading in progress, which keeps what was read; null when none runs.
    private CancellationTokenSource? _stop;
    private MapInventory? _map;

    // The selection the window keeps, so a filter that hides it and is then
    // undone finds it again.
    private string? _selection;

    // Set while the rows are replaced, so the selection changes the list makes
    // by itself are not taken for the person's.
    private bool _filling;

    // Counts the calls to ShowAsync, so only the latest one hides the bar.
    private int _showing;

    // The mark of each item's file, by the item's id, as the marks stood when
    // the folder was shown: what the bar's mark filter and grouping read.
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
        // Handled too: the list's scroll viewer handles the pointer it is
        // pressed with on the empty part below the rows.
        AddHandler(TappedEvent, new TappedEventHandler(OnViewTapped), true);
        // The commands live in the window's content bar, not in this tree: an
        // element has one parent.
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
        // Another folder: the old folder's rows, graph and total must not
        // stay up during the walk. The same folder keeps them until the new
        // ones replace them.
        if (_shownFolder is null || !FolderPaths.Comparer.Equals(_shownFolder, place.Path))
            ClearForOtherFolder();
        // Shapes only where no row is up: a folder read again keeps its rows
        // until the new ones replace them.
        if (Rows.Visibility != Visibility.Visible) Reading.Begin(FileListDisplay.List, _host.ReadingShownBefore);
        Stopped.IsOpen = false;
        ReadingText.Text = FoldersText.Format("Map_Reading_Format", MapKindText.Count(0));
        ReadingLine.Visibility = Visibility.Visible;

        // Leaving the folder cancels the window's token and drops the reading;
        // Stop cancels this one alone and keeps what was read.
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
            // The walk reads every file of the folder and below: off the UI thread.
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

        // The marks of the items' files, read after any write still pending.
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

    // The folder whose inventory the view holds; null while it holds none.
    private string? _shownFolder;

    // A file's mark is its folder's store's, by its name: the items of a map
    // lie in many folders, each read once.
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

    // The folder shown, kept to read it again once an item has gone to the bin.
    private FolderPlace? _place;

    private FileMark MarkOf(MapItem item) => _marks.GetValueOrDefault(item.Id, FileMark.None);

    // Takes away what the old folder's inventory drew: the lists, the graph,
    // the total, the truncation bar and any message.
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

    // Stops the reading and keeps the items found so far (spec: the person can
    // stop it); the list then says the reading was stopped.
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

        // Only the kinds the folder holds get a box: a box that filters
        // nothing is one more thing to read (spec, Intention).
        var present = map.Items.Select(i => i.Kind).ToHashSet();
        foreach ((MapItemKind kind, CheckBox box) in _kindBoxes)
            box.Visibility = present.Contains(kind) ? Visibility.Visible : Visibility.Collapsed;

        // The bar's Filter offers the families the folder holds, and says how
        // many items its file types and marks hide.
        FolderViewOptions options = _host.ViewOptions;
        var labels = new LabelView(map.Items.Select(i => i.Path), options, FoldersToolCatalog.Labels);
        _host.SetFilterState(MapFileFamilies.PresentIn(map.Items), MapItemArrangement.CountHidden(map.Items, MarkOf, options, labels),
            labels.Present);

        int shown = Fill(map);

        // A filter that leaves no row (spec, Open 33): one line in the middle
        // of the list, as File Explorer says a search found nothing; the
        // header and the boxes stay, so the filter can be undone where it was set.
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

    // The bar's choices changed. The sort and the filters by file type and by
    // mark apply to the items; grouping by type is the sections by kind,
    // grouping by a property is one section per label, and the other groupings
    // leave the list flat. The bar's View is disabled here (LockView): the map
    // shows a list by its nature.
    void IFoldersToolView.ViewOptionsChanged(FolderViewOptions options) => Show();

    // Fills the list with the rows the boxes and the bar keep, sorted as the
    // bar says, flat or by sections as its grouping says, and answers how many
    // there are. By sections, a kind left without a row has no title.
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

        // What was selected stays selected through a new arrangement or a mark.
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
            // One section per label, an item with two labels in both (a row each,
            // so a selection is told by the item), the items with none last.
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
        // What the session really starts with: the always-read files plus the
        // name and description of each skill and agent, so the figure is the
        // inventory's and not the sum of the rows shown. An estimate: "About".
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

                // A selection this tool cannot show (a photo chosen in the file
                // tool, a row the filter hides) stays the window's, but the panel
                // closes: it would describe something not on screen.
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

    // Tells the window's bar whether "Apply marks…" is on offer: the file items
    // shown (the filters applied) that carry a Delete mark, and how to list
    // them when the person applies. A server is a few lines of a file shared
    // with other items, not a file of its own: it never takes part. Two items of
    // one file count once.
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

    // The mark of the file items given, through the one command a menu or a key
    // will call (a server takes none). The rows and the bar change at once, the
    // store of each file's folder follows, after any write pending.
    internal void SetMarks(IReadOnlyList<MapItem> items, FileMark mark)
    {
        MapItem[] files = [.. items.Where(i => i.Kind != MapItemKind.McpServer)];
        // While the marks are applied the plan the person confirmed must not move.
        if (files.Length == 0 || _map is not { } map || _host.ApplyingMarks) return;
        foreach (MapItem item in files)
        {
            // Every item of the same file carries the file's mark.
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

    // The boxes of the Show menu. The bar's file types and marks are applied
    // after them (MapItemArrangement.Keep).
    private MapListFilter CurrentFilter() => new(AlwaysReadBox.IsChecked == true, _hiddenKinds);

    // The panel of an item.
    private UIElement DetailsOf(MapInventory map, MapItem item)
    {
        _graph = null;
        return _details = MapDetails.For(map, item, BuildGraphMenu, g => _graph = g);
    }

    // The graph of the panel last built, none when the item has no link.
    private MapLinkGraph? _graph;

    // The panel last built, for the self-check to read the order of its sections.
    private UIElement? _details;

    internal (string Text, string? ToolTip)? DetailsValueForReview(string label) => DetailsSheet.ValueOf(_details, label);

    internal IReadOnlyList<string> DetailsSectionsForReview() => MapDetails.SectionTitles(_details);

    // The path the window keeps for an item: its file, plus "#name" for a
    // server, which shares its file with the others (MapItem.Id).
    private static string SelectionOf(MapInventory map, MapItem item) =>
        System.IO.Path.Combine(map.Folder, item.Id.Replace('/', System.IO.Path.DirectorySeparatorChar));

    // A file chosen in another tool selects its item here too.
    private static bool Matches(MapInventory map, MapItem item, string selection) =>
        FolderPaths.Comparer.Equals(SelectionOf(map, item), selection)
        || (item.Kind != MapItemKind.McpServer && FolderPaths.Comparer.Equals(item.Path, selection));

    // The row last added to the selection, which the window's path and the
    // single panel follow.
    private MapRow? _lastSelected;

    // The sections of the list as it is grouped now (title, rows), none when flat.
    private IReadOnlyList<(string Title, int Count)> _sections = [];

    // The items selected, each once: an item with two labels has a row in each
    // section, and selecting one selects the item.
    private List<MapRow> SelectedRows() =>
        [.. Rows.SelectedItems.OfType<MapRow>().DistinctBy(r => r.Item.Id)];

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling || _map is not { } map) return;
        if (e.AddedItems.OfType<MapRow>().LastOrDefault() is { } added) _lastSelected = added;
        ShowSelection(map);
    }

    // One item has its own panel; several, the panel of the group, as in the
    // file tool (SelectionDetails); the window keeps the last one selected.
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

    // A click on the view's empty part (below the rows, on the header) clears
    // the selection, as in File Explorer and the file tool. A click on a row, a
    // button, a scroll bar or a bar above the list keeps it.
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

    // A tooltip and a name for a button that shows only a glyph.
    private static void Label(FrameworkElement button, string key)
    {
        string text = FoldersText.Get(key);
        ToolTipService.SetToolTip(button, text);
        AutomationProperties.SetName(button, text);
    }

    // The size of each row's file, top to bottom, null where the item has none
    // (a server): what the self-check reads to see the sort.
    internal IReadOnlyList<long?> RowSizesForReview => [.. RowsInOrder().Select(r => r.Item.Size)];

    internal IReadOnlyList<string> RowNamesForReview => [.. RowsInOrder().Select(r => r.Item.Name)];

    private IEnumerable<MapRow> RowsInOrder() => _rows;

    // The self-check's ways to the states of boards 12.8a and 12.8c, and to
    // a filter that leaves no row.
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

    // Whether the reading's line is on screen with its Stop button, the line
    // it says, and the bar that says the reading was stopped.
    internal bool ReadingShownForReview =>
        ReadingLine.Visibility == Visibility.Visible && StopButton.Visibility == Visibility.Visible;

    internal string ReadingTextForReview => ReadingText.Text;

    // Whether the grey list shapes stand in the place of the rows, and as
    // which layout.
    internal bool ReadingShapesShownForReview => Reading.IsShown && Reading.Display == FileListDisplay.List && Reading.ShapeCountForReview > 0;

    internal bool RowsShownForReview => Rows.Visibility == Visibility.Visible;

    internal bool StoppedShownForReview => Stopped.IsOpen;

    internal string StoppedMessageForReview => Stopped.Message;

    // Presses Stop, as a click does.
    internal void StopForReview() => OnStopClick(StopButton, new RoutedEventArgs());

    // Selects these items as Ctrl+click on each would, in that order, so the
    // last one is the one the window keeps. False when one is not in the list.
    internal bool SelectForReview(IReadOnlyList<string> names)
    {
        MapRow?[] rows = [.. names.Select(n => RowForReview(n))];
        if (rows.Any(r => r is null)) return false;
        Rows.SelectedItems.Clear();
        foreach (MapRow? row in rows) Rows.SelectedItems.Add(row);
        Rows.ScrollIntoView(rows[^1]);
        return true;
    }

    // The names of the items selected now, each once, in the list's order.
    internal IReadOnlyList<string> SelectedNamesForReview =>
        [.. SelectedRows().OrderBy(r => _rows.IndexOf(r) is var at && at >= 0 ? at : int.MaxValue).Select(r => r.Name)];

    // A click on the empty part of the view, through the handler a click takes.
    // True when it cleared a selection and none is left.
    internal bool TapEmptyForReview() => ClearSelectionUnlessOn(Rows) && Rows.SelectedItems.Count == 0;

    // The titles of the sections of the list now, with their row counts; none
    // when it is flat.
    internal IReadOnlyList<(string Title, int Count)> SectionsForReview => _sections;
}
