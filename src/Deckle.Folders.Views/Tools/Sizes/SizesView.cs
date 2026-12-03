using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Deckle.Core;

namespace Deckle.Folders.Views;

// The sizes tool's centre (spec, Sizes; boards 12.7, 12.21, 12.23).
//
// How an analysis runs. ShowAsync starts a SizeScan, which reads the disk on
// the thread pool, and stays on the UI thread only to look at it: every tick it
// takes the scan's partial report and updates the rows in place. A folder not
// measured yet shows "…" (12.23). The token the window hands over is cancelled
// when the person goes to another place or another tool; it stops the view
// from updating, not the scan: the next ShowAsync cancels the scan of a place
// the person left and follows again the one of the place they came back to.
//
// When the disk is not read again. The window calls ShowAsync on navigation,
// on a tool switch and on Refresh (F5) alike. A show of the place already on
// screen is a Refresh unless the window told the view it left in between (Left), which is coming
// back to this tool: that is how the two are told apart without changing the
// tool seam. SizeReportReuse decides from there: Refresh always measures again,
// even after a stopped or failed analysis (SizesBugNotes.md).
internal sealed partial class SizesView : UserControl, IFoldersToolView
{
    // How often the list follows a running analysis: often enough to read as
    // live, rarely enough that a large folder's rows are not rebuilt for
    // nothing (a snapshot copies the place's row list).
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(200);

    private const string LooseKey = "\u0000loose";

    private readonly IFoldersToolHost _host;
    private readonly ObservableCollection<SizeRow> _rows = [];
    private readonly SizesPanel _panel;
    private FolderPlace? _place;

    // The report on screen, and the report of the last analysis that ran to
    // the end, which the places beneath it are re-rooted from.
    private SizeReport? _report;
    private SizeReport? _measured;

    private SizeScan? _scan;
    private bool _leftSinceShown;

    // When an analysis of which place last ended, for Refresh's tooltip; it
    // stays while a new analysis of the same place runs.
    private (string Place, DateTimeOffset At)? _lastRun;

    // The heavy file picked in the panel, shown under its folder's row.
    private HeavyFile? _heavy;

    // The selection to show once the analysis ends: the window's when the
    // folder was shown, then the person's own as they click.
    private string? _wanted;

    // Set while the rows are changed by the view, so the selection changes the
    // list makes by itself are not taken for the person's.
    private bool _filling;

    // What the details panel holds: the selected file's or folder's own
    // details first (spec, Looking at files 7), then the folder's total and its
    // heaviest files, which stay whatever is selected (Freeing space 2). The
    // two are one element for the window's life; only the slot changes.
    private readonly StackPanel _details = new();
    private readonly ContentPresenter _itemSlot = new();
    private CancellationTokenSource? _itemLoading;

    // The selection's own details above the folder's panel; a row with no
    // path of its own (the place's loose files) has none.
    private void SelectItem(string? path)
    {
        _itemLoading?.Cancel();
        _itemSlot.Content = null;
        if (path is not null && _place is not null && !FolderPaths.Comparer.Equals(path, _place.Path)
            && Entry(path) is { } entry)
        {
            _itemLoading = new CancellationTokenSource();
            _itemSlot.Content = FileDetails.For(entry, _place.Path, _host, _itemLoading.Token);
        }
        _host.Select(path, _details);
    }

    private static FolderEntry? Entry(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                var folder = new DirectoryInfo(path);
                return new FolderEntry(folder.Name, folder.FullName, true, null, folder.LastWriteTime);
            }
            var file = new FileInfo(path);
            return file.Exists ? new FolderEntry(file.Name, file.FullName, false, file.Length, file.LastWriteTime) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public SizesView(IFoldersToolHost host)
    {
        _host = host;
        _panel = new SizesPanel(host.Icons);
        _details.Children.Add(_itemSlot);
        _details.Children.Add(_panel);
        InitializeComponent();
        Rows.ItemsSource = _rows;
        HeaderName.Text = FoldersText.Get("Sizes_HeaderName");
        HeaderSize.Text = FoldersText.Get("Sizes_HeaderSize");
        StopButton.Content = FoldersText.Get("Sizes_Stop");
        AutomationProperties.SetName(Progress, FoldersText.Get("Sizes_Progress_Name"));
        AutomationProperties.SetName(Rows, FoldersText.Get("Tool_Sizes"));
        _panel.HeavyPicked += OnHeavyPicked;
        SizesReview.Register(host, this);
    }

    FrameworkElement IFoldersToolView.Content => this;

    // Explicit, from the window: Unloaded arrives late after a quick switch,
    // after the next ShowAsync has already read the flag.
    void IFoldersToolView.Left() => _leftSinceShown = true;

    public async Task ShowAsync(FolderPlace place, string? selection, CancellationToken cancellation)
    {
        bool cameBack = _leftSinceShown;
        _leftSinceShown = false;

        bool newPlace = _place is null || !FolderPaths.Comparer.Equals(_place.Path, place.Path);
        bool refresh = !newPlace && !cameBack;

        // The window cancels the token alike on a tool switch and on a folder
        // change, so the token never stops the scan: this show decides. Back
        // on the same place, the scan the person left (running, or finished
        // while they were away) is followed again; anything else is stopped,
        // since a scan of a folder the person left would take the disk for
        // nothing.
        SizeScan? left = _scan;
        bool follow = SizeReportReuse.Follows(place.Path, refresh, left);
        if (!follow) left?.Cancel();

        SizeReport? reuse = follow ? null : SizeReportReuse.For(place.Path, refresh, _report, _measured);
        _place = place;
        ShowRefreshLabel();
        if (newPlace)
        {
            _heavy = null;
            Replace([]);
        }
        _wanted = selection;

        if (reuse is not null)
        {
            Show(reuse, progress: null);
            return;
        }

        // The panel is about the folder from the start and fills in as the
        // analysis goes (12.23).
        SelectItem(selection);
        SizeScan scan;
        if (follow) scan = left!;
        else
        {
            scan = SizeScan.Start(place.Path, new SizeScanOptions { Gate = SizesReview.GateFor(_host) });
            _scan = scan;
        }
        while (!scan.Completion.IsCompleted)
        {
            Show(scan.Snapshot(), scan.Progress);
            await Task.WhenAny(scan.Completion, Task.Delay(Tick));
            if (cancellation.IsCancellationRequested) return;
        }

        SizeReport report = await scan.Completion;
        if (cancellation.IsCancellationRequested || !ReferenceEquals(_scan, scan)) return;
        _scan = null;
        if (report.IsComplete) _measured = report;
        Show(report, progress: null);
    }

    private void Show(SizeReport report, SizeProgress? progress)
    {
        _report = report;
        if (report.FinishedAt is { } at) _lastRun = (report.Place, at);
        ShowRefreshLabel();
        ShowStatus(report, progress);
        ShowRows(report);
        _panel.Show(report, FolderPaths.DisplayName(report.Place));

        // The selection is shown once the list stops moving; while the
        // analysis runs, a row the person selects keeps its selection as it
        // moves up the list.
        if (report.State != SizeScanState.Running) ShowSelection(report, _wanted);
    }

    private void ShowStatus(SizeReport report, SizeProgress? progress)
    {
        bool running = report.State == SizeScanState.Running;
        string total = EntryFormat.Size(report.TotalBytes, FoldersText.Culture);
        ShareLine.Text = report.State == SizeScanState.Failed
            ? ""
            : FoldersText.Format(report.IsComplete ? "Sizes_Share_Total_Format" : "Sizes_Share_Measured_Format", total);

        // Stopped, the line says how far the analysis got, as it said while it
        // ran; the rows not measured keep their "…" (spec, Open 33).
        StateLine.Text = report.State switch
        {
            SizeScanState.Running when progress is { ChildFolders: >= 0 } p =>
                FoldersText.Format("Sizes_Progress_Format", p.ChildFoldersMeasured, p.ChildFolders),
            SizeScanState.Running => FoldersText.Get("Sizes_Progress_Reading"),
            SizeScanState.Cancelled when report.Folders.Count > 0 =>
                FoldersText.Format("Sizes_Stopped_Format", report.MeasuredFolders, report.Folders.Count),
            SizeScanState.Cancelled => FoldersText.Get("Sizes_Stopped"),
            SizeScanState.Completed when report.FinishedAt is { } at => Moment(at, "Sizes_Finished_Format", "Sizes_Finished_Earlier_Format"),
            _ => "",
        };

        StopButton.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        Progress.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        if (progress is { ChildFolders: > 0 } known)
        {
            Progress.IsIndeterminate = false;
            Progress.Value = (double)known.ChildFoldersMeasured / known.ChildFolders;
        }
        else
        {
            Progress.IsIndeterminate = running;
        }

        long unreadable = report.UnreadableFolders;
        string? notice = report.PlaceUnreadable
            ? FoldersText.Get("Sizes_PlaceUnreadable")
            : unreadable == 1
                ? FoldersText.Get("Sizes_Unreadable_One")
                : unreadable > 1
                    ? FoldersText.Format("Sizes_Unreadable_Many_Format", unreadable.ToString("N0", FoldersText.Culture))
                    : null;
        // What the totals leave out, said under the status line, one sentence
        // each, on one line when they fit.
        var leftOut = new List<string>(2);
        if (report.LinksSkipped == 1) leftOut.Add(FoldersText.Get("Sizes_LinksSkipped_One"));
        else if (report.LinksSkipped > 1)
            leftOut.Add(FoldersText.Format("Sizes_LinksSkipped_Many_Format", report.LinksSkipped.ToString("N0", FoldersText.Culture)));
        if (report.OnlineOnlyFiles == 1)
            leftOut.Add(FoldersText.Format("Sizes_OnlineOnly_One_Format", EntryFormat.Size(report.OnlineOnlyBytes, FoldersText.Culture)));
        else if (report.OnlineOnlyFiles > 1)
            leftOut.Add(FoldersText.Format("Sizes_OnlineOnly_Many_Format",
                report.OnlineOnlyFiles.ToString("N0", FoldersText.Culture), EntryFormat.Size(report.OnlineOnlyBytes, FoldersText.Culture)));
        LeftOutLine.Text = string.Join(" ", leftOut);
        LeftOutLine.Visibility = leftOut.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        UnreadableNotice.Message = notice ?? "";
        UnreadableNotice.IsOpen = notice is not null;

        string? message = report.PlaceFailure switch
        {
            FolderListingFailure.NotFound => FoldersText.Get("Files_NotFound"),
            FolderListingFailure.AccessDenied => FoldersText.Get("Files_AccessDenied"),
            FolderListingFailure.None when report.State == SizeScanState.Failed => FoldersText.Get("Sizes_Failed"),
            FolderListingFailure.None when report.IsComplete && report.Folders.Count == 0 && report.LooseFileCount == 0
                => FoldersText.Get("Files_Empty"),
            FolderListingFailure.None => null,
            _ => FoldersText.Get("Files_Unreadable"),
        };
        Message.Text = message ?? "";
        Message.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // "Analyze again (F5)", and beneath it when this place was last
    // analysed (12.21).
    private void ShowRefreshLabel()
    {
        string? detail = _lastRun is { } run && _place is not null && FolderPaths.Comparer.Equals(run.Place, _place.Path)
            ? Moment(run.At, "Sizes_Refresh_Today_Format", "Sizes_Refresh_Earlier_Format")
            : null;
        _host.SetRefreshLabel(FoldersText.Get("Sizes_Refresh"), detail);
    }

    private static string Moment(DateTimeOffset at, string todayKey, string earlierKey)
    {
        SizeAnalysisMoment moment = SizeAnalysisMoment.Of(at.LocalDateTime, DateTime.Now, FoldersText.Culture);
        return FoldersText.Format(moment.IsToday ? todayKey : earlierKey, moment.Text);
    }

    // The rows of a report, in its order (heaviest first, a folder not measured
    // yet last), with the picked heavy file under the row of its folder. An
    // analysis that failed shows no row: what it read before the error is no
    // size of anything, and its message stands alone.
    private void ShowRows(SizeReport report)
    {
        if (report.State == SizeScanState.Failed)
        {
            Replace([]);
            return;
        }
        var wanted = new List<SizeRow>(report.Folders.Count + 2);
        string? heavyUnder = _heavy is null ? null : TopFolderOf(_heavy, report.Place);

        if (report.LooseFileCount > 0)
        {
            SizeRow loose = RowFor(SizeRowKind.LooseFiles, LooseKey, null);
            loose.Name = FoldersText.Format("Sizes_LooseFiles_Format", report.LooseFileCount.ToString("N0", FoldersText.Culture));
            loose.Size = EntryFormat.Size(report.LooseFilesBytes, FoldersText.Culture);
            loose.Share = report.LooseFilesShare;
            wanted.Add(loose);
            if (heavyUnder == LooseKey) wanted.Add(HeavyRow(_heavy!, report));
        }

        foreach (FolderSizeRow folder in report.Folders)
        {
            SizeRow row = RowFor(SizeRowKind.Folder, folder.Path, folder.Path);
            row.Name = folder.Name;
            row.Size = folder.Bytes is long bytes ? EntryFormat.Size(bytes, FoldersText.Culture) : FoldersText.Get("Sizes_Pending");
            row.Share = folder.Share;
            row.Warning = folder.UnreadableFolders switch
            {
                0 => "",
                1 => FoldersText.Get("Sizes_RowUnreadable_One"),
                long n => FoldersText.Format("Sizes_RowUnreadable_Many_Format", n.ToString("N0", FoldersText.Culture)),
            };
            wanted.Add(row);
            if (heavyUnder is not null && FolderPaths.Comparer.Equals(heavyUnder, folder.Path))
                wanted.Add(HeavyRow(_heavy!, report));
        }

        Replace(wanted);
    }

    private SizeRow HeavyRow(HeavyFile file, SizeReport report)
    {
        SizeRow row = RowFor(SizeRowKind.HeavyFile, "\u0000heavy" + file.Path, file.Path);
        row.Name = file.Name;
        row.Size = EntryFormat.Size(file.Size, FoldersText.Culture);
        row.Share = report.TotalBytes <= 0 ? 0 : (double)file.Size / report.TotalBytes;
        // Under its top folder's row, the rest of the way is what is left to
        // say: "HEIC" for Téléphone\HEIC\IMG.heic, nothing when it lies in it.
        string relative = file.FolderRelativeTo(report.Place);
        int slash = relative.IndexOf(System.IO.Path.DirectorySeparatorChar);
        row.Where = slash < 0 ? "" : relative[(slash + 1)..];
        return row;
    }

    // The key of the row a heavy file sits under: the place's own files, or the
    // sub-folder of the place that holds it.
    private static string TopFolderOf(HeavyFile file, string place)
    {
        string relative = file.FolderRelativeTo(place);
        if (relative.Length == 0) return LooseKey;
        int slash = relative.IndexOf(System.IO.Path.DirectorySeparatorChar);
        string top = slash < 0 ? relative : relative[..slash];
        return System.IO.Path.Join(place, top);
    }

    private SizeRow RowFor(SizeRowKind kind, string key, string? path) =>
        _rows.FirstOrDefault(r => r.Key == key) ?? new SizeRow(kind, key, path);

    // Brings the list to the wanted rows by moving, inserting and removing,
    // never by replacing the whole list, so a running analysis does not reset
    // the scroll position or the person's selection.
    private void Replace(List<SizeRow> wanted)
    {
        SizeRow? selected = Rows.SelectedItem as SizeRow;
        _filling = true;
        try
        {
            var keep = new HashSet<SizeRow>(wanted);
            for (int i = _rows.Count - 1; i >= 0; i--)
                if (!keep.Contains(_rows[i])) _rows.RemoveAt(i);
            for (int i = 0; i < wanted.Count; i++)
            {
                int at = _rows.IndexOf(wanted[i]);
                if (at < 0) _rows.Insert(i, wanted[i]);
                else if (at != i) _rows.Move(at, i);
            }
            if (selected is not null && keep.Contains(selected) && !ReferenceEquals(Rows.SelectedItem, selected))
                Rows.SelectedItem = selected;
        }
        finally
        {
            _filling = false;
        }
    }

    // Shows the selection the window keeps: a folder's row, or one of the
    // heaviest files under its folder's row. Anything else, a file the file
    // tool selected for instance, stays the window's selection without a row.
    private void ShowSelection(SizeReport report, string? selection)
    {
        SizeRow? row = null;
        if (selection is not null)
        {
            HeavyFile? heavy = report.Heaviest.FirstOrDefault(f => FolderPaths.Comparer.Equals(f.Path, selection));
            if (heavy is not null && _heavy?.Path != heavy.Path)
            {
                _heavy = heavy;
                ShowRows(report);
            }
            row = _rows.FirstOrDefault(r => r.Path is not null && FolderPaths.Comparer.Equals(r.Path, selection));
        }

        _filling = true;
        try
        {
            Rows.SelectedItem = row;
            if (row is not null) Rows.ScrollIntoView(row);
        }
        finally
        {
            _filling = false;
        }
        _panel.Mark(row?.Kind == SizeRowKind.HeavyFile ? row.Path : null);
        SelectItem(selection);
    }

    // A row asks the shell for its icon when the list realizes its container,
    // so a folder of many sub-folders asks only for those on screen, and drops
    // the request when the container is recycled (as FilesView does).
    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is not SizeRow row) return;
        if (args.InRecycleQueue)
        {
            row.ReleaseIcon();
            return;
        }
        _ = row.LoadIconAsync(_host.Icons, (int)Math.Round(IconCellSize * (XamlRoot?.RasterizationScale ?? 1.0)));
    }

    private const double IconCellSize = 16;

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_filling) return;
        var row = Rows.SelectedItem as SizeRow;
        _wanted = row?.Path;

        // The picked heavy file's row says where that file is; once the
        // person selects another row, it has nothing more to say.
        if (_heavy is not null && row?.Kind != SizeRowKind.HeavyFile)
        {
            _heavy = null;
            if (_report is not null) ShowRows(_report);
        }
        _panel.Mark(row?.Kind == SizeRowKind.HeavyFile ? row.Path : null);
        SelectItem(row?.Path);
    }

    // A click on one of the heaviest files in the panel selects it in the main
    // list, under the row of its folder, which shows where it is (12.21).
    private void OnHeavyPicked(HeavyFile file)
    {
        if (_report is null) return;
        _heavy = file;
        _wanted = file.Path;
        ShowRows(_report);
        SizeRow? row = _rows.FirstOrDefault(r => r.Kind == SizeRowKind.HeavyFile);
        _filling = true;
        try
        {
            Rows.SelectedItem = row;
            if (row is not null) Rows.ScrollIntoView(row);
        }
        finally
        {
            _filling = false;
        }
        SelectItem(file.Path);
    }

    // With one click set in Windows the first click already entered the
    // folder: entering again would go one folder deeper.
    private void OnRowsDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (ClickToOpen.IsSingleClick(SingleClickForReview)) return;
        if ((e.OriginalSource as FrameworkElement)?.DataContext is SizeRow row) Enter(row);
    }

    // Windows set to "Single-click to open an item": a plain click opens the
    // row as a double-click does, as in the file tool (ClickToOpen).
    private void OnRowsTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!ClickToOpen.IsSingleClick(SingleClickForReview)) return;
        TapRow(e.OriginalSource as DependencyObject, (DependencyObject)sender);
    }

    // The row is the source's own, unless the caller (the self-check) names it.
    private void TapRow(DependencyObject? source, DependencyObject items, SizeRow? row = null)
    {
        if (!ClickToOpen.OpensOnTap(true, source, items, readKeyboard: row is null)) return;
        row ??= (source as FrameworkElement)?.DataContext as SizeRow;
        if (row is not null) Enter(row);
    }

    // Windows' click mode forced for the walk (null: as Windows is set).
    internal bool? SingleClickForReview { get; set; }

    // A plain click on the row of that path, through the handler a click takes.
    // False when no such row is shown.
    internal bool ClickRowForReview(string path)
    {
        SizeRow? row = Rows.Items.OfType<SizeRow>().FirstOrDefault(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));
        if (row is null) return false;
        Rows.ScrollIntoView(row);
        Rows.UpdateLayout();
        if (Rows.ContainerFromItem(row) is not FrameworkElement container) return false;
        if (ClickToOpen.IsSingleClick(SingleClickForReview)) TapRow(container, Rows, row);
        return true;
    }

    private void OnRowsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && Rows.SelectedItem is SizeRow row)
        {
            Enter(row);
            e.Handled = true;
        }
    }

    // Goes into a folder through the window, as the file tool does; the report
    // in hand is re-rooted there when it holds that folder (ShowAsync).
    private void Enter(SizeRow row)
    {
        if (row.Kind != SizeRowKind.Folder || row.Path is null || _place is null) return;
        _host.Open(_place.Enter(row.Path));
    }

    // Stops the analysis and keeps what it measured (12.23); Refresh runs it
    // again.
    private void OnStopClick(object sender, RoutedEventArgs e) => _scan?.Cancel();

    // What SizesReview reads and presses for the self-check.
    internal SizeProgress? ProgressForReview => _scan?.Progress;

    // The scan the view follows, to tell one scan from a restarted one.
    internal object? ScanForReview => _scan;

    internal void StopForReview() => OnStopClick(StopButton, new RoutedEventArgs());

    internal bool ShowsCompleteReportForReview => _scan is null && _report is { IsComplete: true };
}
