using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Folders.Views;

// The menu of a photo's tile, the same as the one of an item in the file tool
// (ItemMenu): from the right click, the menu key, Shift+F10 and the button of
// three dots at the tile's corner. Open shows the photo large, as a
// double-click does; Show in File Explorer and Move to the Recycle Bin act on
// the tile the menu was asked on, and a mark goes to every photo selected. A
// tile asked on that is not in the selection is selected alone first.
//
// Rename by date taken… acts on every photo selected (PhotosView.Rename).
//
// A photo moved to the bin leaves the gallery by the folder being read again,
// as after the application of the marks, so the counters follow.
internal sealed partial class PhotosView
{
    private readonly IRecycleBin _bin;
    private readonly IFileLauncher _launcher;

    // True from the moment "Rename by date taken…" is chosen until the folder
    // is shown again, so a second choice waits.
    private bool _renaming;

    private void OnTileMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PhotoTile tile } anchor) BuildMenu(tile).ShowAt(anchor);
    }

    // The button of three dots of a row (FileRowTemplates asks its owner).
    public void ShowRowMenu(FrameworkElement anchor, FileRow row)
    {
        if (TileOf(row) is { } tile) BuildMenu(tile).ShowAt(anchor);
    }

    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (TileOf((e.OriginalSource as FrameworkElement)?.DataContext) is not { } tile) return;
        MenuFlyout menu = BuildMenu(tile);
        if (e.TryGetPosition(sender, out Windows.Foundation.Point position))
            menu.ShowAt((FrameworkElement)sender, new FlyoutShowOptions { Position = position });
        else if (ContainerOf(tile) is FrameworkElement container)
            menu.ShowAt(container);
        else
            menu.ShowAt((FrameworkElement)sender);
        e.Handled = true;
    }

    private MenuFlyout BuildMenu(PhotoTile tile)
    {
        if (!SelectedTiles().Contains(tile)) SelectOnly(tile);
        PhotoTile[] targets = [.. SelectedTiles()];
        return ItemMenu.Build(new ItemMenuCommands(
            IsFile: true,
            CanClear: targets.Any(t => t.Mark != FileMark.None),
            Open: () => OpenLarge(tile),
            ShowInFolder: () => _ = ShowInFolderAsync(tile),
            Recycle: () => _ = RecycleAsync(tile),
            Mark: mark =>
            {
                if (!_host.ApplyingMarks) _ = SetMark(targets, mark);
            },
            RenameByDate: () => _ = RenameByDateAsync(targets)));
    }

    private async Task ShowInFolderAsync(PhotoTile tile)
    {
        string path = tile.Photo.Path;
        LaunchOutcome outcome = await Task.Run(() => _launcher.ShowInFolder(path));
        switch (outcome.Status)
        {
            case LaunchStatus.Missing:
                await ReadAgainAsync(tile, "Files_Gone_Format");
                break;
            case LaunchStatus.Failed:
                Tell(InfoBarSeverity.Warning, FoldersText.Format("Files_ShowInFolder_Failed_Format", tile.Name));
                break;
        }
    }

    // One photo to the Recycle Bin, as the file tool's menu sends one item:
    // the bin's own outcome says whether it left its folder. A photo Windows
    // kept stays in the gallery, and the bar says so.
    private async Task RecycleAsync(PhotoTile tile)
    {
        if (_host.ApplyingMarks || _place is null) return;
        string path = tile.Photo.Path;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        RecycleOutcome outcome = await Task.Run(() => _bin.RecycleItem(path));
        bool stayed = outcome.Status is RecycleStatus.Refused or RecycleStatus.Failed or RecycleStatus.NotDone;
        bool destroyed = outcome.Status == RecycleStatus.DeletedForGood;
        DeckleFoldersSource.Log.ItemsRecycled(
            1, outcome.Status == RecycleStatus.Recycled ? 1 : 0, stayed ? 1 : 0, destroyed ? 1 : 0, clock.ElapsedMilliseconds);

        if (destroyed) Tell(InfoBarSeverity.Error, FoldersText.Format("Files_Recycle_Destroyed_Format", tile.Name));
        else if (stayed) Tell(InfoBarSeverity.Warning, FoldersText.Format("Files_Recycle_Stayed_Format", tile.Name));
        if (outcome.LeftItsFolder) await ReadAgainAsync(tile, null);
    }

    // The folder read again without the photo that is gone, the selection kept
    // on another photo.
    private async Task ReadAgainAsync(PhotoTile gone, string? noticeKey)
    {
        if (_place is not { } place) return;
        if (noticeKey is not null) Tell(InfoBarSeverity.Warning, FoldersText.Format(noticeKey, gone.Name));
        string? keep = SelectedTiles().FirstOrDefault(t => t != gone)?.Photo.Path;
        await ShowAsync(place, keep, CancellationToken.None);
    }

    // The folder the bar below was last used for: it closes when the view shows
    // another folder, so it never speaks of files that are not on screen.
    private string? _applyFolder;

    private void CloseApplyResultOutsideItsFolder()
    {
        if (_place is not { } place || !FolderPaths.Comparer.Equals(_applyFolder ?? "", place.Path))
            ApplyResult.IsOpen = false;
    }

    private void Tell(InfoBarSeverity severity, string message)
    {
        if (_place is { } place) _applyFolder = place.Path;
        ApplyResult.Severity = severity;
        ApplyResult.Title = "";
        ApplyResult.Message = message;
        ApplyResult.IsOpen = true;
    }
}
