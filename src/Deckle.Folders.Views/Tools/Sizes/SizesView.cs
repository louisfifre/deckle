using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed class SizesView : UserControl, IFoldersToolView
{
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(200);

    private readonly IFoldersToolHost _host;
    private readonly FilesView _list;
    private readonly SizesPanel _panel;
    private FolderPlace? _place;

    private SizeReport? _report;
    private SizeReport? _measured;

    private SizeScan? _scan;
    private bool _leftSinceShown;

    private (string Place, DateTimeOffset At)? _lastRun;

    private readonly StackPanel _details = new();
    private readonly ContentPresenter _itemSlot = new();
    private CancellationTokenSource? _itemLoading;

    private readonly StackPanel _barCommands = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly TextBlock _state = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressBar _progress = new() { Width = 120, Maximum = 1, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly Button _stop = new() { Visibility = Visibility.Collapsed };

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

    void IFoldersToolView.ViewOptionsChanged(FolderViewOptions options) => ((IFoldersToolView)_list).ViewOptionsChanged(options);

    void IFoldersToolView.Left() => _leftSinceShown = true;

    private void OnListSelected(string? path, UIElement? details)
    {
        _itemLoading?.Cancel();
        _itemLoading = null;
        _itemSlot.Content = details;
        _panel.Mark(path);
        _host.Select(path, _details);
    }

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

    private void OnStopClick(object sender, RoutedEventArgs e) => _scan?.Cancel();

    internal SizeProgress? ProgressForReview => _scan?.Progress;

    internal object? ScanForReview => _scan;

    internal void StopForReview() => OnStopClick(_stop, new RoutedEventArgs());

    internal bool ShowsCompleteReportForReview => _scan is null && _report is { IsComplete: true };

    internal SizesPanel PanelForReview => _panel;

    internal DateTimeOffset? LastRunForReview =>
        _lastRun is { } run && _place is not null && FolderPaths.Comparer.Equals(run.Place, _place.Path) ? run.At : null;

    internal FilesView ListForReview => _list;
}
