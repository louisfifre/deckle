using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed partial class PhotosView
{
    private readonly PhotoDescriptions? _descriptions;
    private PhotoDescriptionRun? _run;

    private string? _resultFolder;

    private readonly Dictionary<string, PhotoDescriptionRun> _endedAway = new(FolderPaths.Comparer);

    private async void OnDescribeClick(object sender, RoutedEventArgs e) => await DescribeFolderAsync();

    internal async Task DescribeFolderAsync()
    {
        if (_descriptions is null || _place is not { } place || _tiles.Count == 0) return;
        DescribeResult.IsOpen = false;
        List<PhotoFile> photos = [.. _tiles.Select(t => t.Photo).Where(p => !p.IsVideo)];
        if (photos.Count == 0) return;
        (PhotoDescriptionRun? run, PhotoDescriptionFailure? notReady) = await _descriptions.StartFolderAsync(place.Path, photos);
        if (_place is null || !FolderPaths.Comparer.Equals(_place.Path, place.Path)) return;
        if (notReady is { } failure)
        {
            ShowSetupFailure(failure);
            return;
        }
        Follow(run);
    }

    private void OnStopDescribingClick(object sender, RoutedEventArgs e) => _run?.Stop();

    private void ShowDescribing()
    {
        if (_place is not { } place || !FolderPaths.Comparer.Equals(_resultFolder ?? "", place.Path))
            DescribeResult.IsOpen = false;
        Follow(_place is { } p ? _descriptions?.RunOf(p.Path) : null);

        if (_run is null && _place is { } here && _endedAway.Remove(FolderPaths.Normalize(here.Path), out PhotoDescriptionRun? ended))
            ShowRunEnd(ended);
    }

    private void Follow(PhotoDescriptionRun? run)
    {
        if (!ReferenceEquals(_run, run))
        {
            if (_run is { } left) Leave(left);
            _run = run;
            if (run is not null)
            {
                run.Changed -= OnAwayRunChanged;
                _endedAway.Remove(run.Folder);
                run.Changed += OnRunChanged;
            }
        }
        ShowRun();
    }

    private void Leave(PhotoDescriptionRun run)
    {
        run.Changed -= OnRunChanged;
        if (run.IsRunning) run.Changed += OnAwayRunChanged;
        else _endedAway[run.Folder] = run;
    }

    private void OnAwayRunChanged(PhotoDescriptionRun run)
    {
        if (run.IsRunning) return;
        run.Changed -= OnAwayRunChanged;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (ReferenceEquals(run, _run)) return;
            _endedAway[run.Folder] = run;
        });
    }

    private void OnRunChanged(PhotoDescriptionRun run) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!ReferenceEquals(run, _run)) return;
            ShowRun();
        });

    private void ShowRun()
    {
        bool hasPhotos = _descriptions is not null && _tiles.Any(t => !t.IsVideo);
        if (_run is { IsRunning: true } run)
        {
            int described = run.Described;
            DescribingText.Text = FoldersText.Format("Photos_Describe_Progress_Format", described, run.Total);
            DescribingBar.Maximum = Math.Max(1, run.Total);
            DescribingBar.Value = described;
            Describing.Visibility = Visibility.Visible;
            DescribeButton.Visibility = Visibility.Collapsed;
            return;
        }

        Describing.Visibility = Visibility.Collapsed;
        DescribeButton.Visibility = hasPhotos ? Visibility.Visible : Visibility.Collapsed;
        if (_run is { } ended)
        {
            ShowRunEnd(ended);
            ended.Changed -= OnRunChanged;
            _run = null;
        }
    }

    private void ShowRunEnd(PhotoDescriptionRun run)
    {
        if (run.State == PhotoDescriptionRunState.Failed && run.SetupFailure is { } setup)
        {
            ShowSetupFailure(setup);
            return;
        }

        DescribeResult.ActionButton = null;
        if (run.State == PhotoDescriptionRunState.Stopped)
        {
            DescribeResult.Severity = InfoBarSeverity.Informational;
            DescribeResult.Title = FoldersText.Format("Photos_Describe_Stopped_Format", run.Described, run.Total);
            DescribeResult.Message = "";
        }
        else
        {
            DescribeResult.Severity = run.Failed > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success;
            DescribeResult.Title = FoldersText.Format("Photos_Describe_Done_Format", run.Described, run.Total);
            DescribeResult.Message = run.Failed > 0 ? PhotoText.Count("Photos_Describe_Failed", run.Failed) : "";
        }
        OpenResult();
    }

    private void ShowSetupFailure(PhotoDescriptionFailure failure)
    {
        DescribeResult.Severity = InfoBarSeverity.Warning;
        DescribeResult.Title = FoldersText.Get("Photos_Describe_NotDone");
        DescribeResult.Message = PhotoDescriptionText.Failure(failure);
        DescribeResult.ActionButton = null;
        if (_descriptions?.OpenSettings is { } open)
        {
            var button = new Button { Content = FoldersText.Get("Photos_Description_Settings") };
            button.Click += (_, _) => open();
            DescribeResult.ActionButton = button;
        }
        OpenResult();
    }

    private void OpenResult()
    {
        _resultFolder = _place?.Path;
        DescribeResult.IsOpen = true;
    }

    private void ListenToRunWhileLoaded() => Unloaded += (_, _) => Follow(null);
}
