using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Deckle.Core;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    private readonly NavigationHistory<Destination> _history = new();

    private FolderPlace? Place => (_history.Current as FolderDestination)?.Place;

    private bool AtHome => _history.Current is HomeDestination;

    private Task NavigateTo(FolderPlace place)
    {
        if (!_history.Navigate(new FolderDestination(place))) return Task.CompletedTask;
        _selection = null;
        return ShowPlaceAsync();
    }

    private void NavigateHome()
    {
        if (!_history.Navigate(HomeDestination.Instance)) return;
        _selection = null;
        ShowHome();
    }

    private void ShowDestination()
    {
        _selection = null;
        if (AtHome) ShowHome();
        else _ = ShowPlaceAsync();
    }

    private int _placeRequest;

    public bool ReadingShownBefore { get; private set; }

    private void BeginCentreReading()
    {
        ReadingShownBefore = false;
        string tool = ActiveTool.Id;
        FileListDisplay display = tool is "files" or "photos" ? Bar.Display : FileListDisplay.List;
        CentreReading.Margin = new Thickness(12, display == FileListDisplay.List && tool == "files" ? 40 : 8, 12, 0);
        CentreReading.Begin(display);
    }

    private string? _centreFolder;

    private async Task ShowPlaceAsync()
    {
        FolderPlace place = Place!;
        int request = ++_placeRequest;
        _showing?.Cancel();
        _unreachableShown = null;
        EmptyState.Visibility = Visibility.Collapsed;
        CentreHost.Visibility = Visibility.Visible;
        if (_centreFolder is null || !FolderPaths.Comparer.Equals(_centreFolder, place.Path))
        {
            CentreHost.Visibility = Visibility.Collapsed;
            BeginCentreReading();
        }
        _centreFolder = place.Path;
        MarkActiveTool();
        SetTopRowEnabled(true);
        BackButton.IsEnabled = _history.CanGoBack;
        ForwardButton.IsEnabled = _history.CanGoForward;
        UpButton.IsEnabled = place.Parent is not null;
        SelectFolderItem(place.Root);
        _treeShown = ShowFolderTreeAsync(place);
        _ = Address.ShowAsync(place);

        AddedFolderReachability reach = await Task.Run(() => AddedFolderReach.Check(place.Root.Path));
        if (request != _placeRequest) return;
        NoteReach(place.Root.Path, reach);
        if (reach != AddedFolderReachability.Reachable)
        {
            ShowUnreachable(place.Root, reach);
            return;
        }
        _showingFolder = true;
        await ShowCurrentToolAsync();
    }

    private void ShowHome()
    {
        ++_placeRequest;
        _showing?.Cancel();
        _unreachableShown = null;
        _showingFolder = false;
        _centreFolder = null;
        CentreReading.End();
        Select(null, null);
        MarkActiveTool();
        SetTopRowEnabled(false);
        SelectHomeItem();
        _treeShown = ShowFolderTreeAsync(null);
        Address.ShowHome();

        if (_folders.Folders.Count == 0)
        {
            CentreHost.Content = null;
            CentreHost.Visibility = Visibility.Collapsed;
            EmptyState.Visibility = Visibility.Visible;
            return;
        }

        EmptyState.Visibility = Visibility.Collapsed;
        CentreHost.Visibility = Visibility.Visible;
        Home.Show(Grouping);
        CentreHost.Content = Home;
        BackButton.IsEnabled = _history.CanGoBack;
        ForwardButton.IsEnabled = _history.CanGoForward;
        RefreshButton.IsEnabled = true;
        SearchButton.IsEnabled = true;
    }

    private void SetTopRowEnabled(bool enabled)
    {
        BackButton.IsEnabled = enabled;
        ForwardButton.IsEnabled = enabled;
        UpButton.IsEnabled = enabled;
        RefreshButton.IsEnabled = enabled;
        SearchButton.IsEnabled = enabled;
        foreach (UIElement button in ToolButtons.Children)
            if (button is Microsoft.UI.Xaml.Controls.Control control) control.IsEnabled = enabled;
    }

    private void GoBack()
    {
        if (_history.GoBack() is null) return;
        ShowDestination();
    }

    private void GoForward()
    {
        if (_history.GoForward() is null) return;
        ShowDestination();
    }

    private void GoUp()
    {
        if (Place?.Parent is { } parent) _ = NavigateTo(parent);
    }

    private void Refresh()
    {
        if (AtHome)
        {
            _reachChecked = CheckFolderReachAsync();
            ShowHome();
            return;
        }
        if (Place is null) return;
        _reachChecked = CheckFolderReachAsync();
        _ = ShowPlaceAsync();
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => GoBack();
    private void OnForwardClick(object sender, RoutedEventArgs e) => GoForward();
    private void OnUpClick(object sender, RoutedEventArgs e) => GoUp();
    private void OnRefreshClick(object sender, RoutedEventArgs e) => Refresh();

    private void OnRefreshAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        Refresh();
        args.Handled = true;
    }

    private void OnBackAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (Address.IsEditing) return;
        GoBack();
        args.Handled = true;
    }

    private void OnForwardAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (Address.IsEditing) return;
        GoForward();
        args.Handled = true;
    }

    private void OnUpAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (Address.IsEditing) return;
        GoUp();
        args.Handled = true;
    }

    public async Task RefreshForReviewAsync()
    {
        if (AtHome)
        {
            Refresh();
            await _reachChecked;
            return;
        }
        if (Place is null) return;
        _reachChecked = CheckFolderReachAsync();
        await ShowPlaceAsync();
        await _reachChecked;
    }

    public string? CurrentFolderForReview => Place?.Root.Path;

    public bool CanGoBackForReview => _history.CanGoBack;

    public bool CanGoForwardForReview => _history.CanGoForward;

    public bool AtHomeForReview => AtHome;

    public bool OpenHomeTileForReview(string path)
    {
        if (_folders.Find(path) is not { } folder) return false;
        OpenHomeTile(folder);
        return true;
    }

    public void GoBackForReview() => GoBack();

    public void NavigateHomeForReview() => NavigateHome();

    public Task<IReadOnlyList<string>> TypeAddressForReviewAsync(string text) => Address.TypeForReviewAsync(text);

    public Task ChooseAddressSuggestionForReviewAsync(string suggestion) => Address.ChooseSuggestionForReviewAsync(suggestion);

    public bool AddressCutsASegmentForReview => Address.HasTrimmedSegment;

    public bool AddressShowsLastSegmentForReview => Address.ShowsLastSegment;

    private void OnAddressAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        Address.EditAddress();
        args.Handled = true;
    }
}
