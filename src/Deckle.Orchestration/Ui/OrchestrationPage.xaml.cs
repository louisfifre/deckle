using System.Collections.Specialized;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;

namespace Deckle.Orchestration;

public sealed partial class OrchestrationPage : Page
{
    public OrchestrationViewModel ViewModel { get; } = new();

    public OrchestrationPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        ViewModel.Entries.CollectionChanged += OnEntriesChanged;
        RefreshElevationAdvisory();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        DuplicateInfo.IsOpen = false;
        NothingNew.Visibility = Visibility.Collapsed;
        ViewModel.Load();
        RefreshElevationAdvisory();
        _ = RefreshMonitorsAsync();
    }

    private async Task RefreshMonitorsAsync()
    {
        try
        {
            IReadOnlyList<DisplayTarget> targets = await Task.Run(DisplayTargets.Enumerate);
            ViewModel.SetMonitors(targets);
        }
        catch (Exception ex)
        {
            ReportFailure("read_monitors", ex);
        }
    }

    private async void OnAddAppClick(object sender, RoutedEventArgs e)
    {
        try
        {
            string? path = await PickExecutableAsync();
            if (path is null) return;
            ShowDuplicate(!ViewModel.AddExecutable(path));
        }
        catch (Exception ex)
        {
            ReportFailure("add_app", ex);
        }
    }

    private async void OnAddRunningClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new RunningProcessDialog(ViewModel.IsListed) { XamlRoot = XamlRoot };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            if (dialog.Selection is { } app)
                ShowDuplicate(!ViewModel.AddRunning(app));
        }
        catch (Exception ex)
        {
            ReportFailure("add_running_app", ex);
        }
    }

    private async void OnChangeExecutableClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not EntryExecutableItem { Row: var row }) return;
        try
        {
            string? path = await PickExecutableAsync();
            if (path is null) return;
            ShowDuplicate(!ViewModel.ChangeExecutable(row, path));
        }
        catch (Exception ex)
        {
            ReportFailure("change_executable", ex);
        }
    }

    private async void OnScanClick(object sender, RoutedEventArgs e)
    {
        ScanButton.IsEnabled = false;
        NothingNew.Visibility = Visibility.Collapsed;
        DuplicateInfo.IsOpen = false;
        try
        {
            ScanResult result = await ViewModel.ScanAsync();
            NothingNew.Visibility = result.Added == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            ReportFailure("scan", ex);
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    private async void OnAddFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FolderPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
            {
                SuggestedStartLocation = PickerLocationId.ComputerFolder,
            };
            PickFolderResult? result = await picker.PickSingleFolderAsync();
            if (result?.Path is { } path)
            {
                ViewModel.AddFolder(path);
                FoldersExpander.IsExpanded = true;
            }
        }
        catch (Exception ex)
        {
            ReportFailure("add_scan_folder", ex);
        }
    }

    private async Task<string?> PickExecutableAsync()
    {
        var picker = new FileOpenPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.ComputerFolder,
        };
        picker.FileTypeFilter.Add(".exe");
        PickFileResult? result = await picker.PickSingleFileAsync();
        return result?.Path;
    }

    private void ShowDuplicate(bool duplicate) => DuplicateInfo.IsOpen = duplicate;

    private static void ReportFailure(string action, Exception ex) =>
        DeckleOrchestrationSource.Log.PageActionFailed(action, ExceptionTypeName.Of(ex), ex.Message);

    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        RefreshElevationAdvisory();

    private void RefreshElevationAdvisory()
    {
        bool anyEntry = ViewModel.Entries.Count > 0;
        DetectionStatus? status = OrchestrationRuntime.StatusProvider?.Invoke();
        ElevationAdvisory.IsOpen = anyEntry && status is { NoticesOnlyAtForeground: true };
    }

    private void OnElevationAdvisoryAction(object sender, RoutedEventArgs e) =>
        OrchestrationRuntime.OpenGeneralSettings?.Invoke();
}
