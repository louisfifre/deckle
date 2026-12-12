using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Deckle.Core;

namespace Deckle.Folders.Views;

// The photo tool's centre, which also holds the videos of the folder (spec, Photos; boards 12.4, 12.5, 12.6, 12.22): the
// photos of the folder as a gallery, the counters of the marks and the
// commands above it. A click selects and fills the panel; a double-click or
// Enter shows the photo large; K and X mark (spec, Behaviours: a click never
// opens the item).
//
// Nothing here touches the disk on the UI thread: the folder is listed, the
// marks read and written, the capture data read and the marks applied off it.
// The gallery is a GridView over an ItemsWrapGrid, which realizes only the
// tiles on screen, so a folder of thousands of photos scrolls as one of ten.
//
// This file holds the gallery and the selection; the photo seen large, the
// description of the folder, and the application of the marks each have
// their partial file.
internal sealed partial class PhotosView : UserControl, IFoldersToolView, IFileRowOwner
{
    private readonly IFoldersToolHost _host;
    private readonly string _moduleDirectory;
    // Shared with the file tool, which shows and sets the same marks.
    private readonly FileMarkQueue _queue;
    private readonly Dictionary<string, CaptureReading> _readings = new(FolderPaths.Comparer);

    private FolderPlace? _place;
    private FileMarkStore? _store;
    // Every photo of the folder, and the ones the bar's sort, filters and
    // grouping show, in the order the gallery, the strip and the large view
    // go through them.
    private List<PhotoTile> _all = [];
    private List<PhotoTile> _tiles = [];
    private PhotoDetails? _details;
    private CancellationTokenSource? _panelLoading;

    // Each ShowAsync takes a number; one that finds a newer number after an
    // await gives way, so a reload never paints over a newer folder.
    private int _showVersion;

    // Set while the tiles are replaced, so the selection changes the gallery
    // makes by itself are not taken for the person's.
    private bool _filling;

    public PhotosView(IFoldersToolHost host, string moduleDirectory, FileMarkQueue queue,
                      IRecycleBin bin, IFileLauncher launcher, PhotoDescriptions? descriptions)
    {
        _host = host;
        _bin = bin;
        _launcher = launcher;
        _moduleDirectory = moduleDirectory;
        _queue = queue;
        _descriptions = descriptions;
        InitializeComponent();
        // The counters and commands live in the window's content bar, not in
        // this tree: an element has one parent.
        Root.Children.Remove(BarContent);
        Root.AddHandler(KeyDownEvent, new KeyEventHandler(OnRootKeyDown), handledEventsToo: true);
        // Handled too: the gallery's scroll viewer handles the pointer it is
        // pressed with on the empty part below the tiles.
        AddHandler(TappedEvent, new TappedEventHandler(OnViewTapped), true);
        ApplyLabels();
        ListenToRunWhileLoaded();
        WatchItemProperties();
        WatchViewProperties();
        AutomationProperties.SetName(MediaRows, FoldersText.Get("Display_List"));
        AutomationProperties.SetName(MediaLargeRows, FoldersText.Get("Display_LargeRows"));
    }

    FrameworkElement IFoldersToolView.Content => this;

    // The folder whose tiles the view holds; null while it holds none.
    private string? _shownFolder;

    public async Task ShowAsync(FolderPlace place, string? selection, CancellationToken cancellation)
    {
        int version = ++_showVersion;
        _host.SetBarCommands(BarContent);
        // The bar's View was chosen while another tool was in the centre.
        FollowBar();
        SyncViewProperties();
        // Another folder: the old folder's tiles, counters and large photo
        // must not stay up while this one is read. The same folder keeps
        // them until the new ones replace them.
        if (_shownFolder is null || !FolderPaths.Comparer.Equals(_shownFolder, place.Path))
        {
            ClearForOtherFolder();
            // Under the list's heading row, which stays.
            Reading.Margin = new Thickness(0, _display == FileListDisplay.List ? 32 : 0, 0, 0);
            Reading.Begin(_display, _host.ReadingShownBefore);
        }
        try
        {
            await ShowFolderAsync(place, selection, cancellation, version);
        }
        finally
        {
            // Also when cancelled or failed; a newer call owns the bar.
            if (version == _showVersion) Reading.End();
        }
    }

    private void ClearForOtherFolder()
    {
        _shownFolder = null;
        LeaveLarge(restoreFocus: false);
        _all = [];
        _tiles = [];
        _host.SetFilterState([], 0);
        _filling = true;
        try
        {
            Gallery.ItemsSource = null;
            MediaRows.ItemsSource = null;
            MediaLargeRows.ItemsSource = null;
        }
        finally
        {
            _filling = false;
        }
        Message.Visibility = Visibility.Collapsed;
        // With no tile the counters and the commands row are hidden.
        ShowCounts();
    }

    private async Task ShowFolderAsync(FolderPlace place, string? selection, CancellationToken cancellation, int version)
    {
        string folder = place.Path;

        // One step of the mark queue: it reads the store after any write
        // still pending for this folder, and builds the tiles off the UI thread.
        (PhotoFolderResult listing, FileMarkStore store, List<PhotoTile> tiles) =
            await _queue.Run(() =>
            {
                PhotoFolderResult l = PhotoFolder.List(folder);
                FileMarkStore s = FoldersToolCatalog.MarkStoreOf(folder);
                List<PhotoTile> t = [.. l.Photos.Select(p => new PhotoTile(p, s.MarkOf(p.Name)))];
                return (l, s, t);
            });
        if (cancellation.IsCancellationRequested || version != _showVersion) return;

        if (_place is null || !FolderPaths.Comparer.Equals(_place.Path, folder)) _readings.Clear();
        _place = place;
        _shownFolder = folder;
        if (_store is { } previous) previous.SaveFailedChanged -= OnStoreSaveFailedChanged;
        _store = store;
        store.SaveFailedChanged += OnStoreSaveFailedChanged;
        ShowMarksFileState(store);
        _all = tiles;
        LeaveLarge(restoreFocus: false);

        _filling = true;
        try
        {
            ApplyArrangement();
            PhotoTile? selected = selection is null
                ? null
                : _tiles.FirstOrDefault(t => FolderPaths.Comparer.Equals(t.Photo.Path, selection));
            if (selected is not null)
            {
                SelectOnly(selected);
                ScrollTo(selected);
            }
        }
        finally
        {
            _filling = false;
        }

        string? message = listing.Failure switch
        {
            FolderListingFailure.None => tiles.Count == 0
                ? FoldersText.Get("Photos_Empty")
                : _tiles.Count == 0 ? FoldersText.Get("Photos_NoMatch") : null,
            FolderListingFailure.NotFound => FoldersText.Get("Files_NotFound"),
            FolderListingFailure.AccessDenied => FoldersText.Get("Files_AccessDenied"),
            _ => FoldersText.Get("Files_Unreadable"),
        };
        Message.Text = message ?? "";
        Message.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;

        ShowCounts();
        CloseApplyResultOutsideItsFolder();
        ShowDescribing();
        await ShowPanelAsync();
    }

    // ── Counters and commands ─────────────────────────────────────────────

    private MarkCounts Counts()
    {
        int keep = 0, delete = 0;
        foreach (PhotoTile tile in _tiles)
        {
            if (tile.Mark == FileMark.Keep) keep++;
            else if (tile.Mark == FileMark.Delete) delete++;
        }
        return new MarkCounts(_tiles.Count - keep - delete, keep, delete);
    }

    // "215 unmarked · 160 to keep · 37 to delete" (12.4). What is left
    // to sort leads, in the stronger weight the board gives it.
    private void ShowCounts()
    {
        MarkCounts counts = Counts();
        // The counters count what is shown; a filter that hides some says so.
        ShownRun.Text = _tiles.Count < _all.Count
            ? FoldersText.Format("Photos_Count_Shown_Format", _tiles.Count, _all.Count)
            : "";
        UnmarkedRun.Text = FoldersText.Format("Photos_Count_Unmarked_Format", counts.Unmarked);
        KeepRun.Text = FoldersText.Format("Photos_Count_Keep_Format", counts.Keep);
        DeleteRun.Text = FoldersText.Format("Photos_Count_Delete_Format", counts.Delete);
        Counters.Visibility = _all.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        // A folder with no photo has nothing to apply:
        // the row is empty and the message below says why (Open 33).
        Commands.Visibility = _tiles.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _host.SetBarCommands(BarContent);

        // "Apply marks…" is the window's: it offers it while the photos shown
        // hold a Delete mark, and asks for them when the person applies.
        _host.SetMarksInView(_shownFolder, counts.Delete,
            () => [.. _tiles.Select(t => t.Photo)]);
    }

    // The two bars about the marks file, from the store just shown: a damaged
    // file is told for as long as the folder is shown, a failed save until a
    // later save succeeds.
    private void ShowMarksFileState(FileMarkStore store)
    {
        MarksDamaged.Title = FoldersText.Get("Photos_MarksDamaged_Title");
        MarksDamaged.Message = FoldersText.Get("Photos_MarksDamaged_Message");
        MarksDamaged.IsOpen = store.LoadDamaged;
        ShowNotSaved(store);
    }

    private void ShowNotSaved(FileMarkStore store)
    {
        MarksNotSaved.Title = FoldersText.Get("Marks_NotSaved_Title");
        MarksNotSaved.Message = FoldersText.Get("Marks_NotSaved_Message");
        MarksNotSaved.IsOpen = store.SaveFailed;
    }

    // Raised on the queue's thread, where the save ran; the view may have
    // moved to another folder by the time it lands.
    private void OnStoreSaveFailedChanged() =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_store is { } store) ShowNotSaved(store);
        });

    // ── Selection and the panel ───────────────────────────────────────────

    private IReadOnlyList<PhotoTile> SelectedTiles() => _display == FileListDisplay.Gallery
        ? [.. Gallery.SelectedItems.OfType<PhotoTile>()]
        : [.. Shown.SelectedItems.OfType<FileRow>().Select(TileOf).OfType<PhotoTile>().Distinct()];

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling) return;
        _ = ShowPanelAsync();
    }

    // The panel follows the selection. One photo waits for its capture data,
    // read off the UI thread once per photo and folder visit; several photos
    // show at once, since they show no capture data.
    private async Task ShowPanelAsync()
    {
        _panelLoading?.Cancel();
        var loading = new CancellationTokenSource();
        _panelLoading = loading;

        IReadOnlyList<PhotoTile> selected = SelectedTiles();
        if (selected.Count == 0)
        {
            _details = null;
            _host.Select(null, null);
            return;
        }
        if (selected.Count > 1)
        {
            _details = PhotoDetails.ForMany(selected);
            _host.Select(selected[0].Photo.Path, _details.Element);
            return;
        }

        PhotoTile tile = selected[0];
        bool large = _largeTile is not null;

        // A video has no camera section: its panel waits for its length
        // instead, read once and kept by the tile.
        if (tile.IsVideo)
        {
            await tile.EnsureDurationAsync();
            if (loading.IsCancellationRequested) return;
            _details = PhotoDetails.For(tile, null, large, _tiles.IndexOf(tile) + 1, _tiles.Count, _descriptions);
            _host.Select(tile.Photo.Path, _details.Element);
            return;
        }

        if (!_readings.TryGetValue(tile.Photo.Path, out CaptureReading? reading))
        {
            string path = tile.Photo.Path;
            reading = await Task.Run(() => CaptureDataReader.Read(path));
            if (loading.IsCancellationRequested) return;
            _readings[path] = reading;
        }

        _details = PhotoDetails.For(tile, reading, large, _tiles.IndexOf(tile) + 1, _tiles.Count, _descriptions);
        _host.Select(tile.Photo.Path, _details.Element);
    }

    // ── Marks ─────────────────────────────────────────────────────────────

    // K, X or a button of the panel. Pressing the mark the photos already
    // carry takes it off, as pressing a pressed toggle releases it: the way
    // back to "unmarked" needs no third key. Marking changes nothing on
    // the disk but the app's own store (spec, Behaviours).
    private void MarkSelection(FileMark mark)
    {
        IReadOnlyList<PhotoTile> targets = _largeTile is { } large ? [large] : SelectedTiles();
        if (targets.Count == 0 || _host.ApplyingMarks) return;
        FileMark next = targets.All(t => t.Mark == mark) ? FileMark.None : mark;
        SetMark(targets, next);
    }

    private Task SetMark(IReadOnlyList<PhotoTile> tiles, FileMark mark)
    {
        foreach (PhotoTile tile in tiles) tile.Mark = mark;
        ShowSelectionMark();
        ShowCounts();
        // A photo that no longer meets the mark filter, or moves to another
        // section, follows the bar's choices at once.
        if (_host.ViewOptions.Group == FileGrouping.Mark || _host.ViewOptions.HiddenMarks.Count > 0) Rearrange();

        if (_store is not { } store) return Task.CompletedTask;
        string[] names = [.. tiles.Select(t => t.Name)];
        Task write = _queue.Run(() => store.Mark(names, mark));
        // The panel's properties group reads the mark again, after the write.
        _details?.Refresh();
        return write;
    }

    // ── The bar's sort, filters and grouping ──────────────────────────────

    // The bar's View: the gallery, the list or the large rows (PhotosView.Rows).
    void IFoldersToolView.DisplayChosen(FileListDisplay display) => ShowDisplay(display);

    void IFoldersToolView.ViewOptionsChanged(FolderViewOptions options) => Rearrange();

    // Sorts, filters and groups the folder's photos by the bar's choices into
    // _tiles and the gallery's source, and says what the filters hide. The
    // caller holds _filling.
    private void ApplyArrangement()
    {
        var byPath = new Dictionary<string, PhotoTile>(FolderPaths.Comparer);
        foreach (PhotoTile tile in _all) byPath[tile.Photo.Path] = tile;
        PhotoArranged arranged = PhotoArrangement.Arrange(_all.Select(t => t.Photo), p => byPath[p.Path].Mark, _host.ViewOptions,
            FoldersToolCatalog.Labels);
        _host.SetFilterState(arranged.FamiliesPresent, arranged.Hidden, arranged.LabelsPresent);

        // Grouped by a property, a photo with two labels is in two sections;
        // the order the strip and the large view walk holds it once.
        _tiles = [.. arranged.Photos.Select(p => byPath[p.Path]).Distinct()];
        _byPath = byPath;
        _sectionHeaders = [];
        bool grouped = _host.ViewOptions.Group != FileGrouping.None;
        if (_display != FileListDisplay.Gallery)
        {
            // The rows of the shown display: the same photos, as the file tool's rows.
            foreach (PhotoTile tile in _all) tile.Row.SetLineProperties(_largeIds);
            if (!grouped)
            {
                Shown.ItemsSource = _tiles.Select(t => t.Row).ToList();
                return;
            }
            List<FileGroup> rowGroups = [.. arranged.Sections.Select(s =>
                new FileGroup(FilesView.SectionHeader(s.Section, s.Photos.Count, _host.ViewOptions.GroupPropertyId), s.Photos.Select(p => byPath[p.Path].Row)))];
            _sectionHeaders = [.. rowGroups.Select(g => g.Title)];
            Shown.ItemsSource = new CollectionViewSource { Source = rowGroups, IsSourceGrouped = true }.View;
            return;
        }
        if (!grouped)
        {
            Gallery.ItemsSource = _tiles;
            return;
        }
        List<PhotoTileGroup> groups = [.. arranged.Sections.Select(s =>
            new PhotoTileGroup(FilesView.SectionHeader(s.Section, s.Photos.Count, _host.ViewOptions.GroupPropertyId), s.Photos.Select(p => byPath[p.Path])))];
        _sectionHeaders = [.. groups.Select(g => g.Title)];
        Gallery.ItemsSource = new CollectionViewSource { Source = groups, IsSourceGrouped = true }.View;
    }

    // The headers of the gallery's sections, top to bottom; none when ungrouped.
    private IReadOnlyList<string> _sectionHeaders = [];

    // The bar's choices changed (or a mark did, under a mark filter): the
    // gallery, the strip and the large view take the new order and the new
    // set. A selection or a large photo the filters hide moves to the next
    // photo shown, in the order it was seen in; with none shown, there is no
    // selection and the large view closes.
    private void Rearrange()
    {
        if (_shownFolder is null) return;
        List<PhotoTile> before = _tiles;
        List<PhotoTile> selected = [.. SelectedTiles()];
        PhotoTile? large = _largeTile;

        _filling = true;
        try
        {
            ApplyArrangement();
            HashSet<PhotoTile> shown = [.. _tiles];
            foreach (PhotoTile tile in selected.Where(shown.Contains)) AddToSelection(tile);
            if (selected.Count > 0 && SelectedTiles().Count == 0 && NextShown(before, selected[^1], shown) is { } next)
            {
                SelectOnly(next);
                ScrollTo(next);
            }
        }
        finally
        {
            _filling = false;
        }

        if (_all.Count > 0)
        {
            Message.Text = _tiles.Count == 0 ? FoldersText.Get("Photos_NoMatch") : "";
            Message.Visibility = _tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        if (large is not null)
        {
            if (_tiles.Count == 0) LeaveLarge(restoreFocus: false);
            else
            {
                _largeTile = _tiles.Contains(large) ? large : NextShown(before, large, [.. _tiles]) ?? _tiles[0];
                _stripFollowing = true;
                try
                {
                    Strip.ItemsSource = _tiles;
                }
                finally
                {
                    _stripFollowing = false;
                }
                ShowLargeTile();
            }
        }
        else
        {
            _ = ShowPanelAsync();
        }
        ShowCounts();
        ShowRun();
    }

    // The photo that follows the one in the order it was seen in and is still
    // shown; failing that, the one before it.
    private static PhotoTile? NextShown(List<PhotoTile> before, PhotoTile from, HashSet<PhotoTile> shown)
    {
        int at = before.IndexOf(from);
        if (at < 0) return null;
        return before.Skip(at + 1).FirstOrDefault(shown.Contains) ?? before.Take(at).LastOrDefault(shown.Contains);
    }

    // The panel's buttons show the mark of what the panel is about, whatever
    // was just marked: one mark when the selection shares it, else none.
    private void ShowSelectionMark()
    {
        ShowLargeMark();
    }

    // ── Keyboard ──────────────────────────────────────────────────────────

    // Heard with the handled events too: the gallery and the buttons keep
    // their own keys, and these come on top of them. Without a modifier only,
    // so Ctrl+X stays what it is everywhere.
    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down)
            || Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
            return;

        switch (e.Key)
        {
            case VirtualKey.K:
                MarkSelection(FileMark.Keep);
                e.Handled = true;
                break;
            case VirtualKey.X:
                MarkSelection(FileMark.Delete);
                e.Handled = true;
                break;
            case VirtualKey.Enter when _largeTile is null && SelectedTiles().Count == 1:
                OpenLarge(SelectedTiles()[0]);
                e.Handled = true;
                break;
            case VirtualKey.Escape when _largeTile is not null:
                LeaveLarge(restoreFocus: true);
                e.Handled = true;
                break;
            case VirtualKey.Left when _largeTile is not null && !IsInStrip(e.OriginalSource):
                MoveLarge(-1);
                e.Handled = true;
                break;
            case VirtualKey.Right when _largeTile is not null && !IsInStrip(e.OriginalSource):
                MoveLarge(+1);
                e.Handled = true;
                break;
        }
    }

    // How a click opens a photo or a video large, as everywhere (ClickToOpen,
    // spec "Moving among folders" 8 and 9): with Windows set to one click a plain
    // click opens it; otherwise a double-click does, and Enter too. Ctrl+click
    // and Shift+click select without opening, and a click on empty space clears
    // the selection.
    private void OnItemsDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        // With one click set in Windows the first click already opened the photo.
        if (IsSingleClick()) return;
        if (ClickToOpen.IsDown(VirtualKey.Control) || ClickToOpen.IsDown(VirtualKey.Shift)) return;
        // Two clicks on the tile's button of three dots are not a request to open it.
        if (ClickToOpen.IsInButton(e.OriginalSource as DependencyObject, (DependencyObject)sender)) return;
        if (TileOf((e.OriginalSource as FrameworkElement)?.DataContext) is { } tile) OpenLarge(tile);
    }

    private void OnItemsTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!IsSingleClick()) return;
        TapTile(e.OriginalSource as DependencyObject, (DependencyObject)sender);
    }

    // The tile is the source's own, unless the caller (the self-check) names it;
    // its click is plain by construction (it does not read the keyboard).
    private void TapTile(DependencyObject? source, DependencyObject items, PhotoTile? tile = null)
    {
        if (!ClickToOpen.OpensOnTap(true, source, items, readKeyboard: tile is null)) return;
        tile ??= TileOf((source as FrameworkElement)?.DataContext);
        if (tile is not null) OpenLarge(tile);
    }

    // Windows' click mode forced for the walk (null: as Windows is set).
    internal bool? SingleClickForReview { get; set; }

    private bool IsSingleClick() => ClickToOpen.IsSingleClick(SingleClickForReview);

    private void OnViewTapped(object sender, TappedRoutedEventArgs e) =>
        ClearSelectionUnlessOn(e.OriginalSource as DependencyObject);

    // A click on the view's empty part (below the tiles, between them) clears
    // the selection, as in File Explorer and the file tool. A click on a tile, a
    // button, a scroll bar or a bar above the gallery keeps it, and so does
    // anything while a photo is seen large.
    private bool ClearSelectionUnlessOn(DependencyObject? source)
    {
        if (_largeTile is not null) return false;
        for (DependencyObject? d = source; d is not null && !ReferenceEquals(d, this); d = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(d))
            if (d is Microsoft.UI.Xaml.Controls.Primitives.SelectorItem or Microsoft.UI.Xaml.Controls.Primitives.ButtonBase
                or Microsoft.UI.Xaml.Controls.Primitives.ScrollBar or InfoBar) return false;
        if (Shown.SelectedItems.Count == 0) return false;
        Shown.SelectedItems.Clear();
        return true;
    }

    // ── Thumbnails ────────────────────────────────────────────────────────

    // A tile asks for its picture when its container is realized and lets it
    // go when the container is recycled (PhotoTile). The size is the tile's
    // in physical pixels.
    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is not PhotoTile tile) return;
        if (args.InRecycleQueue)
        {
            tile.ReleaseThumbnail();
            return;
        }
        _ = tile.LoadThumbnailAsync(_host.Icons, PixelSize(TileWidth));
        if (tile.IsVideo) _ = tile.EnsureDurationAsync();
    }

    private const double TileWidth = 184;

    private int PixelSize(double dips) => (int)Math.Round(dips * (XamlRoot?.RasterizationScale ?? 1.0));

    // ── Labels ────────────────────────────────────────────────────────────

    private void ApplyLabels()
    {
        DescribeButton.Content = FoldersText.Get("Photos_Describe_Folder");
        AutomationProperties.SetName(Gallery, FoldersText.Get("Photos_Gallery"));
        Label(StopDescribingButton, "Photos_Describe_Stop");
        Label(LeaveLargeButton, "Photos_LeaveLarge");
        Label(PreviousButton, "Photos_Previous");
        Label(NextButton, "Photos_Next");
        LargeKeepText.Text = FoldersText.Get("Photos_Mark_Keep");
        LargeDeleteText.Text = FoldersText.Get("Photos_Mark_Delete");
        AutomationProperties.SetName(LargeKeepButton, LargeKeepText.Text);
        AutomationProperties.SetName(LargeDeleteButton, LargeDeleteText.Text);
        AutomationProperties.SetName(Strip, FoldersText.Get("Photos_Strip"));
    }

    private static void Label(FrameworkElement element, string key)
    {
        string text = FoldersText.Get(key);
        ToolTipService.SetToolTip(element, text);
        AutomationProperties.SetName(element, text);
    }
}
