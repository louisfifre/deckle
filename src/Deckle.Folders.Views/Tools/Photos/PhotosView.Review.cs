using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Folders.Views;

internal sealed partial class PhotosView
{
    internal IReadOnlyList<PhotoTile> Tiles => _tiles;

    internal IReadOnlyList<string> SectionHeadersForReview => _sectionHeaders;

    internal bool LargePlayerLoadedForReview => LargePlayer.Source is not null && LargePlayer.Visibility == Visibility.Visible;

    internal bool LargePlayerEmptyForReview => LargePlayer.Source is null;

    internal int AllCountForReview => _all.Count;

    internal string CountersForReview =>
        Counters.Visibility == Visibility.Visible
            ? ShownRun.Text + UnmarkedRun.Text + KeepRun.Text + DeleteRun.Text
            : "";

    internal double ContentTopForReview => Gallery.TransformToVisual(this).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;

    internal bool CountersTrimmedForReview => Counters.Visibility == Visibility.Visible && Counters.IsTextTrimmed;

    internal string? MoveLargeForReview(int step)
    {
        MoveLarge(step);
        return _largeTile?.Name;
    }

    internal bool PlaySignShownForReview(string name, bool inStrip)
    {
        PhotoTile? tile = _tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (tile is null) return false;
        if (inStrip) Strip.ScrollIntoView(tile); else Gallery.ScrollIntoView(tile);
        DependencyObject? container = inStrip ? Strip.ContainerFromItem(tile) : Gallery.ContainerFromItem(tile);
        return container is not null && HasVisiblePlaySign(container);
    }

    internal bool MarkSignShownForReview(string name, FileMark mark)
    {
        PhotoTile? tile = _tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (tile is null) return false;
        Gallery.ScrollIntoView(tile);
        if (Gallery.ContainerFromItem(tile) is not { } container) return false;
        bool keep = HasVisibleGlyph(container, PhotoGlyphs.Keep);
        bool delete = HasVisibleGlyph(container, PhotoGlyphs.Delete);
        return mark switch
        {
            FileMark.Keep => keep && !delete,
            FileMark.Delete => delete && !keep,
            _ => !keep && !delete,
        };
    }

    private static bool HasVisiblePlaySign(DependencyObject parent) => HasVisibleGlyph(parent, PhotoGlyphs.Play);

    private static bool HasVisibleGlyph(DependencyObject parent, string glyph)
    {
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is Microsoft.UI.Xaml.Controls.FontIcon icon && icon.Glyph == glyph && IsShown(icon)) return true;
            if (HasVisibleGlyph(child, glyph)) return true;
        }
        return false;
    }

    private static bool IsShown(UIElement element)
    {
        for (DependencyObject? at = element; at is not null; at = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(at))
        {
            if (at is UIElement { Visibility: Visibility.Collapsed }) return false;
        }
        return true;
    }

    internal Task SetMarkForReview(IReadOnlyList<PhotoTile> tiles, FileMark mark) => SetMark(tiles, mark);

    internal void OpenLargeForReview(string name)
    {
        PhotoTile? tile = _tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (tile is not null) OpenLarge(tile);
    }

    internal async Task DamageMarksFileForReviewAsync()
    {
        if (_place is not { } place || _store is not { } store) return;
        await _queue.Run(() => File.WriteAllText(store.FilePath, "{ not json"));
        await ShowAsync(place, null, CancellationToken.None);
    }

    internal Task ShowAgainForReview() => _place is { } place ? ShowAsync(place, null, CancellationToken.None) : Task.CompletedTask;

    internal string? LargeNameForReview => _largeTile?.Name;

    internal FileMark LargeMarkForReview => _largeTile?.Mark ?? FileMark.None;

    internal bool ClickStripForReview(string name)
    {
        PhotoTile? tile = _tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (tile is null || _largeTile is null) return false;
        Strip.SelectedItem = tile;
        return true;
    }

    internal void PressLargeMarkForReview(FileMark mark)
    {
        ToggleButton button = mark == FileMark.Keep ? LargeKeepButton : LargeDeleteButton;
        button.IsChecked = button.IsChecked != true;
        if (mark == FileMark.Keep) OnLargeKeepClick(button, new RoutedEventArgs());
        else OnLargeDeleteClick(button, new RoutedEventArgs());
    }

    internal void LeaveLargeForReview() => LeaveLarge(restoreFocus: true);

    internal PhotoFile? SelectedPhotoForReview => SelectedTiles() is [var one] ? one.Photo : null;

    internal PhotoDescriptions? DescriptionsForReview => _descriptions;

    internal void StopFolderForReview() => _run?.Stop();

    internal PhotoDescriptionRun? CurrentRunForReview => _place is { } place ? _descriptions?.RunOf(place.Path) : null;

    internal bool ClickTileForReview(string name)
    {
        PhotoTile? tile = _tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (tile is null) return false;
        ScrollTo(tile);
        Shown.UpdateLayout();
        if (ContainerOf(tile) is not FrameworkElement container) return false;
        SelectOnly(tile);
        if (IsSingleClick()) TapTile(container, Shown, tile);
        return true;
    }

    internal bool TapEmptyForReview() => ClearSelectionUnlessOn(Shown) && SelectedTiles().Count == 0;

    internal IReadOnlyList<string> SelectedNamesForReview =>
        [.. _tiles.Where(SelectedTiles().Contains).Select(t => t.Name)];

    internal bool SelectForReview(IReadOnlyList<string> names)
    {
        PhotoTile?[] tiles = [.. names.Select(n => _tiles.FirstOrDefault(t => string.Equals(t.Name, n, StringComparison.OrdinalIgnoreCase)))];
        if (tiles.Any(t => t is null)) return false;
        Shown.SelectedItems.Clear();
        foreach (PhotoTile? tile in tiles) AddToSelection(tile!);
        ScrollTo(tiles[^1]!);
        return true;
    }

    internal (FileListDisplay Display, bool Visible, bool HeadingShown, IReadOnlyList<string> Headings, int Items) DisplayForReview()
    {
        bool visible = ShownHost.Visibility == Visibility.Visible && Shown.Visibility == Visibility.Visible;
        IReadOnlyList<string> headings = RowsHeader.Visibility == Visibility.Visible
            ? [.. Descendants<Microsoft.UI.Xaml.Controls.TextBlock>(RowsHeader).Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text)]
            : [];
        return (_display, visible, RowsHeader.Visibility == Visibility.Visible && _display == FileListDisplay.List, headings, Shown.Items.Count);
    }

    internal bool RowShownForReview(string name)
    {
        PhotoTile? tile = _tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (tile is null || _display == FileListDisplay.Gallery) return false;
        ScrollTo(tile);
        Shown.UpdateLayout();
        return ContainerOf(tile) is { } container
            && Descendants<Microsoft.UI.Xaml.Controls.TextBlock>(container).Any(t => t.Text == name && IsShown(t));
    }
}
