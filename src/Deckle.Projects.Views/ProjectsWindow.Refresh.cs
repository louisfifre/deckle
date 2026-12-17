using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Projects.Views;

public sealed partial class ProjectsWindow
{
    private bool _deactivated;

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            _deactivated = true;
            return;
        }
        if (!_deactivated) return;
        _deactivated = false;
        _ = RefreshPageAsync(RefreshReason.WindowActivated);
    }

    private async Task RefreshPageAsync(RefreshReason reason)
    {
        if (_page is not { } page) return;
        try
        {
            await page.RefreshAsync(reason);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DeckleProjectsSource.Log.ProjectsPageFailed(KindOf(_history.Current!), ExceptionTypeName.Of(ex));
        }
    }

    private void OnRefreshAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = RefreshPageAsync(RefreshReason.Requested);
        args.Handled = true;
    }

    private void OnBackAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!_history.CanGoBack || _history.Current is ProjectsTarget.Home) return;
        GoBack();
        args.Handled = true;
    }
}
