using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

// The sizes tool's centre (spec, Sizes; Freeing space 1 to 6).
//
// The folder is shown by the file tool's own list (FilesView), the same
// control: the same rows, columns, selection, click, menu and keys, the bar's
// view, sort, filters and grouping applied by the same engine. Sizes adds the
// two cells a measure fills, a size on every folder and a share on every row
// (FilesView.Measure.cs), and keeps beside it what it measures: the folder's
// total and its heaviest files in the details panel, whatever is selected, and
// the progress, its Stop and when it ended in the slot of the window's bar.
//
// How an analysis runs. ShowAsync lists the folder, which is instant, and
// starts a SizeScan, which reads the disk on the thread pool, and stays on
// the UI thread only to look at it: every tick it takes the scan's partial
// report and hands it to the list in one batch. A folder not measured yet
// shows a grey shape in place of its size (12.23). The token the window hands
// over is cancelled when the person goes to another place or another tool; it
// stops the view from updating, not the scan: the next ShowAsync cancels the
// scan of a place the person left and follows again the one of the place they
// came back to.
//
// When the disk is not read again. The window calls ShowAsync on navigation,
// on a tool switch and on Refresh (F5) alike. A show of the place already on
// screen is a Refresh unless the window told the view it left in between (Left), which is coming
// back to this tool: that is how the two are told apart without changing the
// tool seam. SizeReportReuse decides from there: Refresh always measures again,
// even after a stopped or failed analysis (SizesBugNotes.md).
//
// The sort. The bar's sort is the window's, kept from one tool to the next, and
// Sizes does not override it: a person who sorts by size sees the largest
// first (descending) as in any list. Folders keep their place while the
// measure runs and the list is sorted once when it ends.
internal sealed class SizesView : UserControl, IFoldersToolView
{
    // How often the list follows a running analysis: often enough to read as
    // live, rarely enough that a large folder's rows are not touched for
    // nothing (a snapshot copies the place's row list).
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(200);

    private readonly IFoldersToolHost _host;
    private readonly FilesView _list;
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

    // What the details panel holds: the selected file's or folder's own
    // details first (spec, Looking at files 7), then the folder's total and its
    // heaviest files, which stay whatever is selected (Freeing space 2). The
    // two are one element for the window's life; only the slot changes.
    private readonly StackPanel _details = new();
    private readonly ContentPresenter _itemSlot = new();
    private CancellationTokenSource? _itemLoading;

    // The progress, its Stop and the state, in the slot of the window's bar.
    // Built here, never in this view's own tree (IFoldersToolHost.SetBarCommands).
    private readonly StackPanel _barCommands = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly TextBlock _state = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressBar _progress = new() { Width = 120, Maximum = 1, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly Button _stop = new() { Visibility = Visibility.Collapsed };

    // The notice said above the list, so a tick does not say it again.
    private string? _noticeText;

    public SizesView(IFoldersToolHost host, string moduleDirectory, FileMarkQueue marks, PhotoDescriptions? descriptions)
    {
        _host = host;
        _panel = new SizesPanel(host.Icons);
        _details.Children.Add(_itemSlot);
        _details.Children.Add(_panel);
        _list = new FilesView(new SizesFilesHost(host, OnListSelected), moduleDirectory, marks,
            new ShellRecycleBin(), new ShellFileLauncher(), descriptions);
        _list.EnableMeasure();
        Content = _list;

        _state.Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"];
        _state.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];
        _stop.Content = FoldersText.Get("Sizes_Stop");
        _stop.Click += OnStopClick;
        AutomationProperties.SetName(_progress, FoldersText.Get("Sizes_Progress_Name"));
        _barCommands.Children.Add(_state);
        _barCommands.Children.Add(_progress);
        _barCommands.Children.Add(_stop);
        _panel.HeavyPicked += OnHeavyPicked;
        SizesReview.Register(host, this);
    }

    FrameworkElement IFoldersToolView.Content => this;

    // The bar's sort, grouping and filters apply to the list as in the file
    // tool; its View does not: Sizes shows the list (SizesFilesHost).
    void IFoldersToolView.ViewOptionsChanged(FolderViewOptions options) => ((IFoldersToolView)_list).ViewOptionsChanged(options);

    // Explicit, from the window: Unloaded arrives late after a quick switch,
    // after the next ShowAsync has already read the flag.
    void IFoldersToolView.Left() => _leftSinceShown = true;

    // What the list selects: its own details for the item, and under them the
    // folder's panel, which stays whatever is selected.
    private void OnListSelected(string? path, UIElement? details)
    {
        _itemLoading?.Cancel();
        _itemLoading = null;
        _itemSlot.Content = details;
        _panel.Mark(path);
        _host.Select(path, _details);
    }

    // The details of a path the list may not hold (a heavy file in a folder
    // below), in the panel's first slot.
    private void SelectItem(string path)
    {
        _itemLoading?.Cancel();
        _itemSlot.Content = null;
        if (_place is not null && !FolderPaths.Comparer.Equals(path, _place.Path) && Entry(path) is { } entry)
        {
            _itemLoading = new CancellationTokenSource();
            _itemSlot.Content = FileDetails.For(entry, _place.Path, _host, _itemLoading.Token);
        }
        _panel.Mark(path);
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
        if (newPlace)
        {
            _report = null;
            _noticeText = null;
        }
        ShowRefreshLabel();
        _host.SetBarCommands(_barCommands);
        _host.LockView(FoldersText.Get("ContentBar_View_Locked_Sizes"));

        // The disk is read on the thread pool from now on, while the list
        // shows the folder: entering a folder is not held up by measuring it.
        SizeScan? scan = null;
        if (reuse is null)
        {
            if (follow) scan = left!;
            else
            {
                scan = SizeScan.Start(place.Path, new SizeScanOptions { Gate = SizesReview.GateFor(_host) });
                _scan = scan;
            }
        }
        await _list.ShowAsync(place, selection, cancellation);
        if (cancellation.IsCancellationRequested) return;

        if (reuse is not null)
        {
            Show(reuse, progress: null);
            return;
        }

        while (!scan!.Completion.IsCompleted)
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
        FolderSizes.Record(report);
        if (report.FinishedAt is { } at) _lastRun = (report.Place, at);
        ShowRefreshLabel();
        ShowStatus(report, progress);

        // A failed analysis gives no size: what it read before the error is no
        // size of anything, and its message stands alone.
        bool known = report.State is SizeScanState.Completed or SizeScanState.Cancelled;
        if (report.State != SizeScanState.Failed)
        {
            _list.ApplyMeasure(report.Folders, report.TotalBytes, known, UnreadableBelow);
            if (report.State != SizeScanState.Running) _list.FinishMeasure();
        }
        _panel.Show(report, FolderPaths.DisplayName(report.Place), LeftOut(report));
    }

    private static string UnreadableBelow(long count) => count == 1
        ? FoldersText.Get("Sizes_RowUnreadable_One")
        : FoldersText.Format("Sizes_RowUnreadable_Many_Format", count.ToString("N0", FoldersText.Culture));

    private void ShowStatus(SizeReport report, SizeProgress? progress)
    {
        bool running = report.State == SizeScanState.Running;

        // Stopped, the line says how far the analysis got, as it said while it
        // ran; the rows not measured keep their grey shapes (spec, Open 33).
        _state.Text = report.State switch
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

        _stop.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        _progress.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        if (progress is { ChildFolders: > 0 } known)
        {
            _progress.IsIndeterminate = false;
            _progress.Value = (double)known.ChildFoldersMeasured / known.ChildFolders;
        }
        else
        {
            _progress.IsIndeterminate = running;
        }

        // What is said above the list: a failed analysis, or folders that
        // could not be read. The list says by itself when the folder is gone,
        // refused or empty.
        long unreadable = report.UnreadableFolders;
        (InfoBarSeverity Severity, string Text)? notice = report.State == SizeScanState.Failed && report.PlaceFailure == FolderListingFailure.None
            ? (InfoBarSeverity.Error, FoldersText.Get("Sizes_Failed"))
            : report.PlaceUnreadable
                ? (InfoBarSeverity.Warning, FoldersText.Get("Sizes_PlaceUnreadable"))
                : unreadable == 1
                    ? (InfoBarSeverity.Warning, FoldersText.Get("Sizes_Unreadable_One"))
                    : unreadable > 1
                        ? (InfoBarSeverity.Warning, FoldersText.Format("Sizes_Unreadable_Many_Format", unreadable.ToString("N0", FoldersText.Culture)))
                        : null;
        if (notice?.Text != _noticeText)
        {
            _noticeText = notice?.Text;
            _list.SayNotice(notice?.Severity ?? InfoBarSeverity.Warning, notice?.Text);
        }
    }

    // What the totals leave out, one sentence each: links not followed and
    // files that live only in the cloud. Null when there is nothing to say.
    private static string? LeftOut(SizeReport report)
    {
        var leftOut = new List<string>(2);
        if (report.LinksSkipped == 1) leftOut.Add(FoldersText.Get("Sizes_LinksSkipped_One"));
        else if (report.LinksSkipped > 1)
            leftOut.Add(FoldersText.Format("Sizes_LinksSkipped_Many_Format", report.LinksSkipped.ToString("N0", FoldersText.Culture)));
        if (report.OnlineOnlyFiles == 1)
            leftOut.Add(FoldersText.Format("Sizes_OnlineOnly_One_Format", EntryFormat.Size(report.OnlineOnlyBytes, FoldersText.Culture)));
        else if (report.OnlineOnlyFiles > 1)
            leftOut.Add(FoldersText.Format("Sizes_OnlineOnly_Many_Format",
                report.OnlineOnlyFiles.ToString("N0", FoldersText.Culture), EntryFormat.Size(report.OnlineOnlyBytes, FoldersText.Culture)));
        return leftOut.Count == 0 ? null : string.Join(" ", leftOut);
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

    // A click on one of the heaviest files in the panel shows where it is: its
    // row in the list when the folder holds it, else the row of the folder
    // that holds it, with the file's own details in the panel (12.21).
    private void OnHeavyPicked(HeavyFile file)
    {
        if (_report is null) return;
        if (_list.SelectPath(file.Path)) return;
        string relative = file.FolderRelativeTo(_report.Place);
        if (relative.Length > 0)
        {
            int slash = relative.IndexOf(System.IO.Path.DirectorySeparatorChar);
            string top = slash < 0 ? relative : relative[..slash];
            _list.SelectPath(System.IO.Path.Join(_report.Place, top));
        }
        SelectItem(file.Path);
    }

    // Stops the analysis and keeps what it measured (12.23); Refresh runs it
    // again.
    private void OnStopClick(object sender, RoutedEventArgs e) => _scan?.Cancel();

    // ── What SizesReview reads and presses for the self-check ─────────────

    internal SizeProgress? ProgressForReview => _scan?.Progress;

    // The scan the view follows, to tell one scan from a restarted one.
    internal object? ScanForReview => _scan;

    internal void StopForReview() => OnStopClick(_stop, new RoutedEventArgs());

    internal bool ShowsCompleteReportForReview => _scan is null && _report is { IsComplete: true };

    internal SizesPanel PanelForReview => _panel;

    // When the last analysis of the place shown ended, to the tick.
    internal DateTimeOffset? LastRunForReview =>
        _lastRun is { } run && _place is not null && FolderPaths.Comparer.Equals(run.Place, _place.Path) ? run.At : null;

    // The list Sizes hosts, which the review reads rows and clicks through.
    internal FilesView ListForReview => _list;
}
