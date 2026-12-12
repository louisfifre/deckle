using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Deckle.Core;

namespace Deckle.Folders.Views;

// The file tool's centre, in the display chosen at its bottom right: the
// list, the large rows or the gallery. A click selects an item and opens the
// details panel; it never opens the item (spec, Behaviours). A double-click
// or Enter enters a folder and opens a file in its default application, in
// every display, as File Explorer does.
//
// Several items are selected as in File Explorer (spec, Open 33: Windows'
// conventions): Ctrl+click, Shift+click, Ctrl+A and Shift+arrows, the
// controls' own Extended selection. The panel then says how many and what
// they weigh (SelectionDetails), and Delete sends them all to the Recycle
// Bin. The window keeps one path across tools (IFoldersToolHost.Select): the
// last item selected, so another tool shows the one the person last chose.
//
// The three displays show the same items (FileRow). Only the shown one holds
// them, so only its containers are realized: each is a ListView or a GridView,
// which realizes the items on screen alone, and asks the shell for an item's
// icon or picture when it realizes its container (FileRow.LoadAsync), off the
// UI thread behind the icon seam. A folder of thousands of items scrolls as
// one of ten in each display.
//
// This file holds the displays, the selection and the keys; the row actions
// (FilesView.Actions.cs), the menu and the marks (FilesView.Menu.cs), the
// panel of a photo (FilesView.Photo.cs), the two cells Sizes adds
// (FilesView.Measure.cs) and the
// self-check's hooks (FilesView.Review.cs) each have their partial file.
//
// Sizes hosts this view, not a list of its own: it is the same list, with a
// share column and the size of every folder measured into it, so the two
// cannot drift (SizesView).
internal sealed partial class FilesView : UserControl, IFoldersToolView, IFileRowOwner
{
    private readonly IFoldersToolHost _host;
    private FolderPlace? _place;

    // Every item of the folder, and the ones the bar's filters leave, in the
    // order the bar's sort and grouping give: the order of the controls' items,
    // so an index of the selection is an index of _rows.
    private readonly List<FileRow> _all = [];
    private ObservableCollection<FileRow> _rows = [];

    // The sections when the items are grouped; null when they are not.
    private ObservableCollection<FileGroup>? _groups;

    // Set while the items are replaced or moved to another display, so the
    // selection changes a control makes by itself are not taken for the
    // person's.
    private bool _filling;

    // The item last added to the selection, the path the window keeps.
    private FileRow? _lastSelected;

    public FilesView(IFoldersToolHost host, string moduleDirectory, FileMarkQueue marks,
                     IRecycleBin bin, IFileLauncher launcher, PhotoDescriptions? descriptions = null)
    {
        _host = host;
        _moduleDirectory = moduleDirectory;
        _marks = marks;
        _bin = bin;
        _launcher = launcher;
        _descriptions = descriptions;
        InitializeComponent();
        WatchItemProperties();
        WatchViewProperties();
        SyncViewProperties();
        AutomationProperties.SetName(Header, FoldersText.Get("Files_Columns_Name"));
        AutomationProperties.SetName(Rows, FoldersText.Get("Display_List"));
        AutomationProperties.SetName(LargeRows, FoldersText.Get("Display_LargeRows"));
        AutomationProperties.SetName(Gallery, FoldersText.Get("Display_Gallery"));
        // Handled too: the list's scroll viewer handles the pointer it is
        // pressed with on the empty part below the rows.
        AddHandler(TappedEvent, new TappedEventHandler(OnViewTapped), true);
    }

    FrameworkElement IFoldersToolView.Content => this;

    // The content bar is the window's; it tells the view what it decides.
    void IFoldersToolView.ViewOptionsChanged(FolderViewOptions options) => OnBarOptionsChanged();

    void IFoldersToolView.DisplayChosen(FileListDisplay display) => ShowDisplay(display);

    // Kept by the view, which the window keeps for the tool's whole life: the
    // display stays as chosen from one folder to the next, as File Explorer
    // keeps the last one chosen (spec silent). The bar keeps the sort, the
    // filters and the grouping the same way.
    internal FileListDisplay Display { get; private set; } = FileListDisplay.List;

    // The folder whose rows the view holds; null while it holds none (before
    // the first listing, and from the moment another folder's listing is
    // awaited, when the old rows are taken away).
    private string? _shownFolder;

    // Counts the calls to ShowAsync, so only the latest one hides the bar.
    private int _showCall;

    public async Task ShowAsync(FolderPlace place, string? selection, CancellationToken cancellation)
    {
        int call = ++_showCall;
        // The choice of properties may have changed while this view was not in the window.
        SyncViewProperties();
        // The bar's View was chosen while another tool was in the centre.
        if (_host.Display != Display) ShowDisplay(_host.Display);
        // Another folder: the old folder's rows must not stay up while this
        // one is read. The same folder (Refresh, coming back to the tool)
        // keeps its rows until the new ones replace them.
        if (_shownFolder is null || !FolderPaths.Comparer.Equals(_shownFolder, place.Path))
        {
            ClearForOtherFolder();
            Reading.Begin(Display, _host.ReadingShownBefore);
        }
        try
        {
            await ShowListingAsync(place, selection, cancellation);
        }
        finally
        {
            // Also when cancelled or failed; a newer call owns the bar.
            if (call == _showCall) Reading.End();
        }
    }

    private void ClearForOtherFolder()
    {
        _shownFolder = null;
        _readings.Clear();
        Notice.IsOpen = false;
        foreach (FileRow old in _all) old.Release(Display);
        _all.Clear();
        _realized.Clear();
        _rows = [];
        _groups = null;
        _host.SetFilterState([], 0);
        ReportMarksInView();
        _lastSelected = null;
        _filling = true;
        try
        {
            ItemsOf(Display).ItemsSource = null;
        }
        finally
        {
            _filling = false;
        }
        ShowMessage(null);
    }

    internal ReadingPlaceholder ReadingForReview => Reading;

    private async Task ShowListingAsync(FolderPlace place, string? selection, CancellationToken cancellation)
    {
        FolderListingResult listing = await Task.Run(() => FolderListing.List(place.Path), cancellation);
        // Only the self-check sets a gate, to see the read while it lasts.
        if (FilesReview.GateFor(_host) is { } gate) await gate.WaitAsync(cancellation);
        if (cancellation.IsCancellationRequested) return;
        FileMark[] marks = await ReadMarksAsync(place.Path, listing.Entries);
        if (cancellation.IsCancellationRequested) return;

        _place = place;
        _shownFolder = place.Path;
        foreach (FileRow old in _all) old.Release(Display);
        _all.Clear();
        _all.AddRange(listing.Entries.Select((e, i) => new FileRow(e, marks[i])));
        _realized.Clear();
        foreach (FileRow row in _all)
        {
            row.SetLineProperties(_largeIds);
            row.SetHideExtension(FoldersToolCatalog.ViewProperties.HideExtensions);
        }
        StartMeasuringRows();
        FileRow? selected;
        _filling = true;
        try
        {
            ListViewBase items = ItemsOf(Display);
            ApplyArrangement(items, []);
            ObservableCollection<FileRow> rows = _rows;
            selected = selection is null
                ? null
                : rows.FirstOrDefault(r => FolderPaths.Comparer.Equals(r.Entry.Path, selection));
            items.SelectedItem = selected;
            if (selected is not null) items.ScrollIntoView(selected);
        }
        finally
        {
            _filling = false;
        }
        _lastSelected = selected;

        string? message = listing.Failure switch
        {
            FolderListingFailure.None => _all.Count == 0 ? FoldersText.Get("Files_Empty")
                : _rows.Count == 0 ? FoldersText.Get("Files_AllHidden") : null,
            FolderListingFailure.NotFound => FoldersText.Get("Files_NotFound"),
            FolderListingFailure.AccessDenied => FoldersText.Get("Files_AccessDenied"),
            _ => FoldersText.Get("Files_Unreadable"),
        };
        ShowMessage(message);
        await ShowDetailsAsync(selected);
    }

    private void ShowMessage(string? message)
    {
        Message.Text = message ?? "";
        Message.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // ── Displays ──────────────────────────────────────────────────────────

    // ── Sort, filter and grouping ─────────────────────────────────────────

    private void OnBarOptionsChanged()
    {
        List<FileRow> before = SelectedRows();
        ListViewBase items = ItemsOf(Display);
        bool hadFocus = items.FocusState != FocusState.Unfocused;
        _filling = true;
        try
        {
            ApplyArrangement(items, [.. before]);
        }
        finally
        {
            _filling = false;
        }
        if (hadFocus) items.Focus(FocusState.Programmatic);
        SelectionAfterArrangement(before);
        ShowMessage(_all.Count > 0 && _rows.Count == 0 ? FoldersText.Get("Files_AllHidden") : null);
    }

    // The selection is the same unless the filters took a selected item away,
    // and then the panel follows what is left.
    private void SelectionAfterArrangement(List<FileRow> before)
    {
        if (before.Count > 0 && before.Any(r => !_rows.Contains(r))) _ = ShowSelectionAsync();
    }

    // Sorts, filters and groups the folder's items by the bar's choices and
    // gives them to the control, with these of the old selection still there
    // selected. The caller holds _filling.
    private void ApplyArrangement(ListViewBase items, HashSet<FileRow> selected)
    {
        var byPath = new Dictionary<string, FileRow>(FolderPaths.Comparer);
        foreach (FileRow row in _all) byPath[row.Entry.Path] = row;
        FolderArranged arranged = FolderArrangement.Arrange(_all.Select(r => r.SortEntry), e => byPath[e.Path].Mark, _host.ViewOptions,
            FoldersToolCatalog.Labels);
        _host.SetFilterState(arranged.FamiliesPresent, arranged.Hidden, arranged.LabelsPresent);

        // Grouped by a property, a file with two labels is in two sections: the
        // rows keep the order shown, a file twice, where the control's indexes read.
        _rows = [.. arranged.Entries.Select(e => byPath[e.Path])];
        ReportMarksInView();
        if (_host.ViewOptions.Group == FileGrouping.None)
        {
            _groups = null;
            items.ItemsSource = _rows;
        }
        else
        {
            _groups = [.. arranged.Sections.Select(s =>
                new FileGroup(SectionHeader(s, s.Entries.Count, _host.ViewOptions.GroupPropertyId), s.Entries.Select(e => byPath[e.Path])))];
            items.ItemsSource = new CollectionViewSource { Source = _groups, IsSourceGrouped = true }.View;
        }
        if (selected.Count > 0)
            SelectIndexes(items, [.. Enumerable.Range(0, _rows.Count).Where(i => selected.Contains(_rows[i]))]);
    }

    // A label's section: the label, or "No tags" / "No {property}" for the last one.
    internal static string LabelName(string? label, string? groupPropertyId) =>
        label ?? FoldersText.Format("ContentBar_Group_NoLabel_Format",
            ListColumn.NameOf(groupPropertyId ?? "").ToLower(System.Globalization.CultureInfo.CurrentCulture));

    internal static string SectionHeader(FolderSection section, int count, string? groupPropertyId = null)
    {
        string name = section.Kind switch
        {
            FolderSectionKind.Label => LabelName(section.Label, groupPropertyId),
            FolderSectionKind.Folders => FoldersText.Get("ContentBar_Group_Folders"),
            FolderSectionKind.Family => ContentBar.FamilyName(section.Family!.Value),
            _ => section.Mark switch
            {
                FileMark.Keep => FoldersText.Get("Marks_Keep"),
                FileMark.Delete => FoldersText.Get("Marks_Delete"),
                _ => FoldersText.Get("ContentBar_Mark_None"),
            },
        };
        return FoldersText.Format("ContentBar_Group_Header_Format", name, count);
    }

    // ── Displays ──────────────────────────────────────────────────────────

    // The same folder in another display: the items move to its control with
    // their whole selection, scrolled to the last item selected, and the
    // details panel is left as it is, since what is selected has not
    // changed.
    internal void ShowDisplay(FileListDisplay display)
    {
        _host.SetDisplayShown(display);
        if (display == Display) return;

        ListViewBase from = ItemsOf(Display);
        ListViewBase to = ItemsOf(display);
        int[] selected = [.. SelectedIndexes(from)];
        bool hadFocus = from.FocusState != FocusState.Unfocused;
        FileListDisplay left = Display;
        Display = display;

        _filling = true;
        try
        {
            from.ItemsSource = null;
            from.Visibility = Visibility.Collapsed;
            _realized.Clear();
            foreach (FileRow row in _rows) row.Release(left);

            to.Visibility = Visibility.Visible;
            ApplyArrangement(to, [.. selected.Where(i => i < _rows.Count).Select(i => _rows[i])]);
            if (_lastSelected is not null && selected.Length > 0) to.ScrollIntoView(_lastSelected);
        }
        finally
        {
            _filling = false;
        }

        Header.Visibility = display == FileListDisplay.List ? Visibility.Visible : Visibility.Collapsed;
        if (hadFocus) to.Focus(FocusState.Programmatic);
    }

    // Selects the items at these indexes, in ascending order, one range per
    // run of neighbours: Ctrl+A on a folder of thousands is one range, not
    // thousands of single additions.
    private static void SelectIndexes(ListViewBase items, int[] indexes)
    {
        int start = 0;
        for (int i = 1; i <= indexes.Length; i++)
        {
            if (i < indexes.Length && indexes[i] == indexes[i - 1] + 1) continue;
            items.SelectRange(new ItemIndexRange(indexes[start], (uint)(i - start)));
            start = i;
        }
    }

    private ListViewBase ItemsOf(FileListDisplay display) => display switch
    {
        FileListDisplay.LargeRows => LargeRows,
        FileListDisplay.Gallery => Gallery,
        _ => Rows,
    };

    private FileListDisplay DisplayOf(object control) =>
        ReferenceEquals(control, LargeRows) ? FileListDisplay.LargeRows
        : ReferenceEquals(control, Gallery) ? FileListDisplay.Gallery
        : FileListDisplay.List;

    // ── Icons and pictures ────────────────────────────────────────────────

    // An item asks for what its display draws when the display realizes its
    // container, and drops it when the container is recycled. The sizes are
    // the display's image cells in physical pixels.
    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is not FileRow row) return;
        FileListDisplay display = DisplayOf(sender);
        if (args.InRecycleQueue)
        {
            row.Release(display);
            _realized.Remove(row);
            return;
        }
        _realized.Add(row);
        if (display == FileListDisplay.List && args.ItemContainer.ContentTemplateRoot is DependencyObject root
            && Find<FileListCells>(root) is { } cells)
        {
            cells.Show(_columns, row);
        }
        EnsureStored(row);
        double cell = display switch
        {
            FileListDisplay.LargeRows => LargeIconCellSize,
            FileListDisplay.Gallery => TileIconCellSize,
            _ => IconCellSize,
        };
        _ = row.LoadAsync(_host.Icons, display, PixelSize(cell), PixelSize(TileWidth));
    }

    private const double IconCellSize = 16;
    private const double LargeIconCellSize = 32;
    private const double TileIconCellSize = 64;
    private const double TileWidth = 160;

    private int PixelSize(double dips) => (int)Math.Round(dips * (XamlRoot?.RasterizationScale ?? 1.0));

    // ── Selection and the panel ───────────────────────────────────────────

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling) return;
        if (e.AddedItems.OfType<FileRow>().LastOrDefault() is { } added) _lastSelected = added;
        _ = ShowSelectionAsync();
    }

    // The selection of the shown display, in the folder's order. Read from
    // its ranges of indexes, which Ctrl+A on thousands of items keeps as one.
    private List<FileRow> SelectedRows() =>
        [.. SelectedIndexes(ItemsOf(Display)).Where(i => i < _rows.Count).Select(i => _rows[i]).Distinct()];

    private static IEnumerable<int> SelectedIndexes(ListViewBase items) =>
        items.SelectedRanges
            .OrderBy(r => r.FirstIndex)
            .SelectMany(r => Enumerable.Range(r.FirstIndex, (int)r.Length));

    // One item has its own panel; several, the panel of the group, handed to
    // the window with the last one selected as the path it keeps. An item
    // that left the selection is no longer the last one: the last in the
    // folder's order then is.
    private Task ShowSelectionAsync()
    {
        List<FileRow> selected = SelectedRows();
        if (_lastSelected is null || !selected.Contains(_lastSelected)) _lastSelected = selected.LastOrDefault();
        if (selected.Count <= 1 || _place is null) return ShowDetailsAsync(_lastSelected);

        ForgetPhotoPanel();
        _host.Select(_lastSelected!.Entry.Path, SelectionDetails.For([.. selected.Select(r => r.Entry)], _place.Path));
        return Task.CompletedTask;
    }

    // A photo shows the photo tool's panel (spec, Details panel; 12.15); any
    // other item, its size, date and location (12.1), then what is read of it
    // (FileDetails). The panel's reading stops when the selection moves on.
    private Task ShowDetailsAsync(FileRow? row)
    {
        ForgetPhotoPanel();
        if (row is null)
        {
            _host.Select(null, null);
            return Task.CompletedTask;
        }
        if (IsPhoto(row)) return ShowPhotoDetailsAsync(row);
        var loading = new CancellationTokenSource();
        _panelLoading = loading;
        _host.Select(row.Entry.Path, FileDetails.For(
            row.Entry, _place?.Path ?? System.IO.Path.GetDirectoryName(row.Entry.Path) ?? "", _host, loading.Token));
        return Task.CompletedTask;
    }

    // A click on the view's empty part (below the rows, between the tiles, on
    // the header) clears the selection, as in File Explorer (Louis,
    // 2026-12-02: "on ne peut pas désélectionner"). A click on an item, a
    // button, a scroll bar or the bar above the list keeps it.
    private void OnViewTapped(object sender, TappedRoutedEventArgs e) =>
        ClearSelectionUnlessOn(e.OriginalSource as DependencyObject);

    private bool ClearSelectionUnlessOn(DependencyObject? source)
    {
        for (DependencyObject? d = source; d is not null && !ReferenceEquals(d, this); d = VisualTreeHelper.GetParent(d))
            if (d is SelectorItem or ButtonBase or ScrollBar or InfoBar) return false;
        ListViewBase items = ItemsOf(Display);
        if (items.SelectedRanges.Count == 0) return false;
        items.DeselectRange(new ItemIndexRange(0, (uint)_rows.Count));
        return true;
    }

    // ── Activation and keys ───────────────────────────────────────────────

    // A double-click on the row's button is two clicks on that button, not a
    // request to open the row.
    private void OnItemsDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        // With one click set in Windows the first click already opened the
        // item: opening again would enter the folder twice or start the
        // application twice.
        if (IsSingleClick()) return;
        if (IsInButton(e.OriginalSource as DependencyObject, (DependencyObject)sender)) return;
        if ((e.OriginalSource as FrameworkElement)?.DataContext is FileRow row) Activate(row);
    }

    // Windows set to "Single-click to open an item" (spec, "Moving among
    // folders" 7): a plain left click or a touch tap opens the item as a
    // double-click does. Ctrl+click and Shift+click keep selecting, as does
    // the keyboard. "Point to select", which Windows pairs with the single
    // click and which selects on hover, is not built: WinUI has no native
    // hover-select, and the spec asks only for the open.
    private void OnItemsTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!IsSingleClick()) return;
        TapItem(e.OriginalSource as DependencyObject, (DependencyObject)sender);
    }

    // The row is the source's own, unless the caller (the self-check) names it.
    // The self-check's click is a plain one by construction: it does not read
    // the machine's keyboard, where a Ctrl or Shift held by whoever works on
    // the machine meanwhile would turn it into a selection and open nothing.
    private void TapItem(DependencyObject? source, DependencyObject items, FileRow? row = null)
    {
        if (!ClickToOpen.OpensOnTap(true, source, items, readKeyboard: row is null)) return;
        row ??= (source as FrameworkElement)?.DataContext as FileRow;
        if (row is not null) Activate(row);
    }

    // The click mode Windows is set to; the self-check forces it to see the
    // single click without changing the machine's setting.
    private bool IsSingleClick() => ClickToOpen.IsSingleClick(SingleClickForReview);

    // Enter opens what is selected; Delete sends it to the Recycle Bin, as in
    // File Explorer, but Shift+Delete, which Explorer uses to delete for good,
    // does nothing here: this app never deletes for good. With several items
    // selected, Delete sends them all, and Enter opens none: File Explorer
    // would open each, and a key that starts a dozen applications at once is
    // not one to press by mistake. K and X mark the files selected Keep and
    // Delete, as in the photo tool, and U clears their mark (no other key of
    // the window is U). Keys pressed on a row's button are that button's.
    private void OnItemsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.OriginalSource is ButtonBase) return;
        bool modified = IsDown(VirtualKey.Control) || IsDown(VirtualKey.Menu);
        if (HandleItemKey(e.Key, modified, IsDown(VirtualKey.Shift))) e.Handled = true;
    }

    // What a key does on the rows selected; true when it was taken. The
    // self-check presses the keys through here.
    private bool HandleItemKey(VirtualKey key, bool modified, bool shift)
    {
        List<FileRow> selected = SelectedRows();
        if (selected.Count == 0) return false;
        switch (key)
        {
            case VirtualKey.Enter when selected.Count == 1:
                Activate(selected[0]);
                return true;
            case VirtualKey.Delete when !modified && !shift:
                _ = RecycleAsync(selected);
                return true;
            case VirtualKey.K when !modified:
                return MarkByKey(selected, FileMark.Keep);
            case VirtualKey.X when !modified:
                return MarkByKey(selected, FileMark.Delete);
            case VirtualKey.U when !modified:
                return MarkByKey(selected, FileMark.None);
            default:
                return false;
        }
    }

    private void Activate(FileRow row)
    {
        if (!row.Entry.IsFolder)
        {
            _ = OpenAsync(row);
            return;
        }
        if (_place is not null) _host.Open(_place.Enter(row.Entry.Path));
    }

    private static bool IsDown(VirtualKey key) => ClickToOpen.IsDown(key);

    private static bool IsInButton(DependencyObject? element, DependencyObject stop) => ClickToOpen.IsInButton(element, stop);
}
