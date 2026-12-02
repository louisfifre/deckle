using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Folders.Views;

// Opening an item of the map: a double-click on its row, or Enter on the row
// selected, hands its file to Windows, which opens it in its default
// application, as the file tool does with a file (Louis, 2026-12-02: on the
// map "je ne peux pas l'ouvrir"). A server opens the configuration file that
// declares it. What Windows could not do is said in the bar above the list.
internal sealed partial class MapView
{
    private IFileLauncher _launcher;

    private void OnRowsDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is MapRow row) _ = OpenAsync(row);
    }

    private void OnRowsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || Rows.SelectedItem is not MapRow row) return;
        _ = OpenAsync(row);
        e.Handled = true;
    }

    private async Task OpenAsync(MapRow row)
    {
        Notice.IsOpen = false;
        string path = row.Item.Path;
        IFileLauncher launcher = _launcher;
        LaunchOutcome outcome = await Task.Run(() => launcher.Open(path));
        string? message = outcome.Status switch
        {
            LaunchStatus.Missing => FoldersText.Format("Files_Gone_Format", row.Item.Name),
            LaunchStatus.Failed => FoldersText.Format("Files_Open_Failed_Format", row.Item.Name),
            _ => null,
        };
        if (message is null) return;
        Notice.Message = message;
        Notice.IsOpen = true;
    }

    // The self-check's Enter on the selected row, through its own launcher.
    internal bool OpenSelectedForReview(IFileLauncher launcher)
    {
        if (Rows.SelectedItem is not MapRow row) return false;
        IFileLauncher own = _launcher;
        _launcher = launcher;
        try
        {
            _ = OpenAsync(row);
        }
        finally
        {
            _launcher = own;
        }
        return true;
    }
}
