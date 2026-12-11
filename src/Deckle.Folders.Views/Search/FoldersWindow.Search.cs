using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    private ICommandPaletteProbe _commandPalette = new PackagedCommandPaletteProbe();

    private async void OnSearchClick(object sender, RoutedEventArgs e) => await OpenSearchAsync();

    private async Task OpenSearchAsync()
    {
        ICommandPaletteProbe probe = _commandPalette;
        SearchRoute route = await Task.Run(() => SearchRouting.Choose(probe));
        bool installed = route == SearchRoute.CommandPalette;
        SearchAbsentPanel.Visibility = installed ? Visibility.Collapsed : Visibility.Visible;
        bool unknown = route == SearchRoute.CouldNotCheck;
        SearchAbsentTitle.Visibility = unknown ? Visibility.Collapsed : Visibility.Visible;
        SearchUnknownTitle.Visibility = unknown ? Visibility.Visible : Visibility.Collapsed;
        SearchPresentText.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
        if (SearchButton.Visibility == Visibility.Visible) FlyoutBase.ShowAttachedFlyout(SearchButton);
        else SearchFlyout.ShowAt(TopRowMore);
    }

    private void OnInstallPowerToysClick(object sender, RoutedEventArgs e)
    {
        SearchFlyout.Hide();
        _ = PowerToysInstallPage.OpenAsync();
    }

    private void OnSearchLaterClick(object sender, RoutedEventArgs e) => SearchFlyout.Hide();

    public async Task<bool> OpenSearchForReviewAsync(ICommandPaletteProbe probe)
    {
        _commandPalette = probe;
        await OpenSearchAsync();
        return SearchFlyout.IsOpen;
    }

    public void CloseSearchForReview() => SearchFlyout.Hide();

    public bool IsSearchEnabledForReview => SearchButton.IsEnabled;
}
