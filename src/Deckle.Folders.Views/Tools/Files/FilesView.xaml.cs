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

internal sealed partial class FilesView : UserControl, IFoldersToolView, IFileRowOwner
{
    private readonly IFoldersToolHost _host;
    private FolderPlace? _place;

    private readonly List<FileRow> _all = [];
    private ObservableCollection<FileRow> _rows = [];

    private ObservableCollection<FileGroup>? _groups;

    private bool _filling;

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
        AddHandler(TappedEvent, new TappedEventHandler(OnViewTapped), true);
    }

    FrameworkElement IFoldersToolView.Content => this;

    void IFoldersToolView.ViewOptionsChanged(FolderViewOptions options) => OnBarOptionsChanged();

    void IFoldersToolView.DisplayChosen(FileListDisplay display) => ShowDisplay(display);

    internal FileListDisplay Display { get; private set; } = FileListDisplay.List;

    private string? _shownFolder;

    private int _showCall;

    public async Task ShowAsync(FolderPlace place, string? selection, CancellationToken cancellation)
    {
        int call = ++_showCall;
        SyncViewProperties();
        if (_host.Display != Display) ShowDisplay(_host.Display);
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

    private void SelectionAfterArrangement(List<FileRow> before)
    {
        if (before.Count > 0 && before.Any(r => !_rows.Contains(r))) _ = ShowSelectionAsync();
    }

    private void ApplyArrangement(ListViewBase items, HashSet<FileRow> selected)
    {
        var byPath = new Dictionary<string, FileRow>(FolderPaths.Comparer);
        foreach (FileRow row in _all) byPath[row.Entry.Path] = row;
        FolderArranged arranged = FolderArrangement.Arrange(_all.Select(r => r.SortEntry), e => byPath[e.Path].Mark, _host.ViewOptions,
            FoldersToolCatalog.Labels);
        _host.SetFilterState(arranged.FamiliesPresent, arranged.Hidden, arranged.LabelsPresent);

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

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling) return;
        if (e.AddedItems.OfType<FileRow>().LastOrDefault() is { } added) _lastSelected = added;
        _ = ShowSelectionAsync();
    }

    private List<FileRow> SelectedRows() =>
        [.. SelectedIndexes(ItemsOf(Display)).Where(i => i < _rows.Count).Select(i => _rows[i]).Distinct()];

    private static IEnumerable<int> SelectedIndexes(ListViewBase items) =>
        items.SelectedRanges
            .OrderBy(r => r.FirstIndex)
            .SelectMany(r => Enumerable.Range(r.FirstIndex, (int)r.Length));

    private Task ShowSelectionAsync()
    {
        List<FileRow> selected = SelectedRows();
        if (_lastSelected is null || !selected.Contains(_lastSelected)) _lastSelected = selected.LastOrDefault();
        if (selected.Count <= 1 || _place is null) return ShowDetailsAsync(_lastSelected);

        ForgetPhotoPanel();
        _host.Select(_lastSelected!.Entry.Path, SelectionDetails.For([.. selected.Select(r => r.Entry)], _place.Path));
        return Task.CompletedTask;
    }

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

    private void OnItemsDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (IsSingleClick()) return;
        if (IsInButton(e.OriginalSource as DependencyObject, (DependencyObject)sender)) return;
        if ((e.OriginalSource as FrameworkElement)?.DataContext is FileRow row) Activate(row);
    }

    private void OnItemsTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!IsSingleClick()) return;
        TapItem(e.OriginalSource as DependencyObject, (DependencyObject)sender);
    }

    private void TapItem(DependencyObject? source, DependencyObject items, FileRow? row = null)
    {
        if (!ClickToOpen.OpensOnTap(true, source, items, readKeyboard: row is null)) return;
        row ??= (source as FrameworkElement)?.DataContext as FileRow;
        if (row is not null) Activate(row);
    }

    private bool IsSingleClick() => ClickToOpen.IsSingleClick(SingleClickForReview);

    private void OnItemsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.OriginalSource is ButtonBase) return;
        bool modified = IsDown(VirtualKey.Control) || IsDown(VirtualKey.Menu);
        if (HandleItemKey(e.Key, modified, IsDown(VirtualKey.Shift))) e.Handled = true;
    }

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
