using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal sealed partial class MapView
{
    private IFileLauncher _launcher;

    private void OnRowsDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (ClickToOpen.IsSingleClick(SingleClickForReview)) return;
        if (ClickToOpen.IsDown(VirtualKey.Control) || ClickToOpen.IsDown(VirtualKey.Shift)) return;
        if (ClickToOpen.IsInButton(e.OriginalSource as DependencyObject, (DependencyObject)sender)) return;
        if ((e.OriginalSource as FrameworkElement)?.DataContext is MapRow row) _ = OpenAsync(row);
    }

    private void OnRowsTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!ClickToOpen.IsSingleClick(SingleClickForReview)) return;
        TapRow(e.OriginalSource as DependencyObject, (DependencyObject)sender);
    }

    private void TapRow(DependencyObject? source, DependencyObject items, MapRow? row = null)
    {
        if (!ClickToOpen.OpensOnTap(true, source, items, readKeyboard: row is null)) return;
        row ??= (source as FrameworkElement)?.DataContext as MapRow;
        if (row is not null) _ = OpenAsync(row);
    }

    internal bool? SingleClickForReview { get; set; }

    internal bool ClickSelectedForReview(IFileLauncher launcher)
    {
        if (Rows.SelectedItem is not MapRow row) return false;
        Rows.ScrollIntoView(row);
        Rows.UpdateLayout();
        if (Rows.ContainerFromItem(row) is not FrameworkElement container) return false;
        IFileLauncher own = _launcher;
        _launcher = launcher;
        try
        {
            if (ClickToOpen.IsSingleClick(SingleClickForReview)) TapRow(container, Rows, row);
        }
        finally
        {
            _launcher = own;
        }
        return true;
    }

    private void OnRowsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || e.OriginalSource is ButtonBase || SelectedRows() is not [MapRow row]) return;
        _ = OpenAsync(row);
        e.Handled = true;
    }

    private Task OpenAsync(MapRow row) => OpenAsync(row.Item);

    private async Task OpenAsync(MapItem item)
    {
        Notice.IsOpen = false;
        string path = item.Path;
        IFileLauncher launcher = _launcher;
        LaunchOutcome outcome = await Task.Run(() => launcher.Open(path));
        string? message = outcome.Status switch
        {
            LaunchStatus.Missing => FoldersText.Format("Files_Gone_Format", item.Name),
            LaunchStatus.Failed => FoldersText.Format("Files_Open_Failed_Format", item.Name),
            _ => null,
        };
        if (message is null) return;
        Notice.Message = message;
        Notice.IsOpen = true;
    }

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
