using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Folders.Views;

// The view's side of PhotosReview: the same paths a gesture takes.
internal sealed partial class PhotosView
{
    internal IReadOnlyList<PhotoTile> Tiles => _tiles;

    // The headers the gallery's sections show, top to bottom.
    internal IReadOnlyList<string> SectionHeadersForReview => _sectionHeaders;

    // Whether the large view of a video holds its player with the video set,
    // and whether it is empty (as it is after leaving the large view).
    internal bool LargePlayerLoadedForReview => LargePlayer.Source is not null && LargePlayer.Visibility == Visibility.Visible;

    internal bool LargePlayerEmptyForReview => LargePlayer.Source is null;

    // How many photos the folder holds, shown or not.
    internal int AllCountForReview => _all.Count;

    // What the counters say now, as one line; empty while they are hidden.
    internal string CountersForReview =>
        Counters.Visibility == Visibility.Visible
            ? ShownRun.Text + UnmarkedRun.Text + KeepRun.Text + DeleteRun.Text
            : "";

    // How far below the view's top the first row of photos starts.
    internal double ContentTopForReview => Gallery.TransformToVisual(this).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;

    // Whether the counters are drawn with an ellipsis.
    internal bool CountersTrimmedForReview => Counters.Visibility == Visibility.Visible && Counters.IsTextTrimmed;

    // The photo shown large after the arrow key or the side button of that step.
    internal string? MoveLargeForReview(int step)
    {
        MoveLarge(step);
        return _largeTile?.Name;
    }

    // Whether the named media's tile shows the play sign in the gallery, or in
    // the large view's strip: the sign is looked for in the realized tile, as
    // the person sees it, and counts only when it and everything around it is
    // visible. False for a tile not realized or without a sign.
    internal bool PlaySignShownForReview(string name, bool inStrip)
    {
        PhotoTile? tile = _tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (tile is null) return false;
        if (inStrip) Strip.ScrollIntoView(tile); else Gallery.ScrollIntoView(tile);
        DependencyObject? container = inStrip ? Strip.ContainerFromItem(tile) : Gallery.ContainerFromItem(tile);
        return container is not null && HasVisiblePlaySign(container);
    }

    // Whether the named tile, as realized in the gallery, shows the sign of
    // that mark: Keep's or Delete's glyph, visible; for none, neither sign.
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

    // The marks file of the folder shown, broken as a bad write would leave
    // it, then the folder shown again: the bar of a damaged file. Showing the
    // folder again once the marks are set anew closes it.
    internal async Task DamageMarksFileForReviewAsync()
    {
        if (_place is not { } place || _store is not { } store) return;
        await _queue.Run(() => File.WriteAllText(store.FilePath, "{ not json"));
        await ShowAsync(place, null, CancellationToken.None);
    }

    internal Task ShowAgainForReview() => _place is { } place ? ShowAsync(place, null, CancellationToken.None) : Task.CompletedTask;

    // The name of the photo shown large, null when none is.
    internal string? LargeNameForReview => _largeTile?.Name;

    internal FileMark LargeMarkForReview => _largeTile?.Mark ?? FileMark.None;

    // A click on the strip's thumbnail of the named photo: the selection the
    // click makes, taken by the handler the click reaches.
    internal bool ClickStripForReview(string name)
    {
        PhotoTile? tile = _tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (tile is null || _largeTile is null) return false;
        Strip.SelectedItem = tile;
        return true;
    }

    // A click on Keep or Delete above the large photo: the toggle flips as a
    // click makes it, then the handler the click reaches runs.
    internal void PressLargeMarkForReview(FileMark mark)
    {
        ToggleButton button = mark == FileMark.Keep ? LargeKeepButton : LargeDeleteButton;
        button.IsChecked = button.IsChecked != true;
        if (mark == FileMark.Keep) OnLargeKeepClick(button, new RoutedEventArgs());
        else OnLargeDeleteClick(button, new RoutedEventArgs());
    }

    internal void LeaveLargeForReview() => LeaveLarge(restoreFocus: true);

    // The panel's "Describe this photo" and "Stop", on the photo selected.
    internal PhotoFile? SelectedPhotoForReview => SelectedTiles() is [var one] ? one.Photo : null;

    internal PhotoDescriptions? DescriptionsForReview => _descriptions;

    // "Stop describing the folder" beside the folder's progress bar.
    internal void StopFolderForReview() => _run?.Stop();

    // The folder's run as the view follows it: null once its end is shown.
    internal PhotoDescriptionRun? CurrentRunForReview => _place is { } place ? _descriptions?.RunOf(place.Path) : null;

    // A plain click on that tile, through the handler a click takes, with
    // Windows' click mode as SingleClickForReview says. False when the photo is
    // not in the gallery or its container is not realized.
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

    // A click on the empty part of the view, through the handler a click
    // takes. True when it cleared a selection and none is left.
    internal bool TapEmptyForReview() => ClearSelectionUnlessOn(Shown) && SelectedTiles().Count == 0;

    // The names of the photos selected, in the shown order.
    internal IReadOnlyList<string> SelectedNamesForReview =>
        [.. _tiles.Where(SelectedTiles().Contains).Select(t => t.Name)];

    // Selects these photos as Ctrl+click on each would, in that order. False
    // when one is not in the gallery.
    internal bool SelectForReview(IReadOnlyList<string> names)
    {
        PhotoTile?[] tiles = [.. names.Select(n => _tiles.FirstOrDefault(t => string.Equals(t.Name, n, StringComparison.OrdinalIgnoreCase)))];
        if (tiles.Any(t => t is null)) return false;
        Shown.SelectedItems.Clear();
        foreach (PhotoTile? tile in tiles) AddToSelection(tile!);
        ScrollTo(tiles[^1]!);
        return true;
    }

    // The display shown now, and what it holds on screen: whether its control
    // is visible, whether the heading row is, the headings, and how many rows
    // the control holds.
    internal (FileListDisplay Display, bool Visible, bool HeadingShown, IReadOnlyList<string> Headings, int Items) DisplayForReview()
    {
        bool visible = ShownHost.Visibility == Visibility.Visible && Shown.Visibility == Visibility.Visible;
        IReadOnlyList<string> headings = RowsHeader.Visibility == Visibility.Visible
            ? [.. Descendants<Microsoft.UI.Xaml.Controls.TextBlock>(RowsHeader).Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text)]
            : [];
        return (_display, visible, RowsHeader.Visibility == Visibility.Visible && _display == FileListDisplay.List, headings, Shown.Items.Count);
    }

    // Whether the named photo's row (list or large rows), scrolled into view,
    // shows its name and, once marked, the sign of its mark.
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
