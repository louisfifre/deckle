using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// Opening an item of the map, as the file tool opens one (ClickToOpen): a
// click when Windows is set to single click, otherwise a double-click on its
// row, or Enter on the row selected, hands its file to Windows, which opens it in its default
// application, as the file tool does with a file (Louis, 2026-12-02: on the
// map "je ne peux pas l'ouvrir"). A server opens the configuration file that
// declares it. What Windows could not do is said in the bar above the list.
internal sealed partial class MapView
{
    private IFileLauncher _launcher;

    // With one click set in Windows the first click already opened the item:
    // opening again would start the application twice.
    private void OnRowsDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (ClickToOpen.IsSingleClick(SingleClickForReview)) return;
        // Ctrl and Shift keep selecting (spec, "Moving among folders" 9).
        if (ClickToOpen.IsDown(VirtualKey.Control) || ClickToOpen.IsDown(VirtualKey.Shift)) return;
        if (ClickToOpen.IsInButton(e.OriginalSource as DependencyObject, (DependencyObject)sender)) return;
        if ((e.OriginalSource as FrameworkElement)?.DataContext is MapRow row) _ = OpenAsync(row);
    }

    private void OnRowsTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!ClickToOpen.IsSingleClick(SingleClickForReview)) return;
        TapRow(e.OriginalSource as DependencyObject, (DependencyObject)sender);
    }

    // The row is the source's own, unless the caller (the self-check) names it.
    private void TapRow(DependencyObject? source, DependencyObject items, MapRow? row = null)
    {
        if (!ClickToOpen.OpensOnTap(true, source, items, readKeyboard: row is null)) return;
        row ??= (source as FrameworkElement)?.DataContext as MapRow;
        if (row is not null) _ = OpenAsync(row);
    }

    // Windows' click mode forced for the walk (null: as Windows is set).
    internal bool? SingleClickForReview { get; set; }

    // A plain click on the selected row, through the handler a click takes,
    // and through this launcher. False when no row is selected, or its
    // container is not realized.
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
        // With several items selected Enter opens none, as in the file tool.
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
