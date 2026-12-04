using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Core;
using Windows.System;

namespace Deckle.Folders.Views;

// A photo, or a video, seen large inside the window (spec, Photos; board 12.5). It takes
// the gallery's place and keeps the panel, which then shows the photo's rank
// ("13 of 412"); the arrow keys and the side buttons move to the neighbours,
// Escape and the button at the top right go back to the gallery, on the same
// photo. The picture is the icon seam's, asked for at the frame's size; with
// none, the frame keeps its placeholder. A video plays in the frame itself, in
// a MediaPlayerElement with the system's transport controls, and its picture
// is the poster shown until it plays; it never starts by itself.
//
// Above the photo, Keep and Delete show its mark and set it through the code
// of the keys K and X; beneath it, a strip of the folder's photos, in the
// gallery's order, follows the photo shown and shows another on a click. The
// strip holds the gallery's tiles, so the pictures the gallery already
// loaded are the ones it shows.
internal sealed partial class PhotosView
{
    private PhotoTile? _largeTile;
    private CancellationTokenSource? _largeLoading;

    // Set while the strip's selection is moved by the view, so it is not
    // taken for a click on a thumbnail.
    private bool _stripFollowing;

    private void OpenLarge(PhotoTile tile)
    {
        _largeTile = tile;
        ShownHost.Visibility = Visibility.Collapsed;
        Large.Visibility = Visibility.Visible;
        if (!ReferenceEquals(Strip.ItemsSource, _tiles)) Strip.ItemsSource = _tiles;
        ShowLargeTile();
        LeaveLargeButton.Focus(FocusState.Programmatic);
    }

    private void MoveLarge(int step)
    {
        if (_largeTile is null) return;
        int index = _tiles.IndexOf(_largeTile) + step;
        if (index < 0 || index >= _tiles.Count) return;
        _largeTile = _tiles[index];
        ShowLargeTile();
    }

    // The gallery's selection follows the large photo, so going back lands
    // on it and the panel shows it.
    private void ShowLargeTile()
    {
        if (_largeTile is not { } tile) return;
        int index = _tiles.IndexOf(tile);
        PreviousButton.IsEnabled = index > 0;
        NextButton.IsEnabled = index < _tiles.Count - 1;

        _filling = true;
        try
        {
            SelectOnly(tile);
        }
        finally
        {
            _filling = false;
        }
        LargeRank.Text = FoldersText.Format("Photos_Rank_Format", index + 1, _tiles.Count);
        ShowLargeMark();
        FollowInStrip(tile);
        _ = ShowPanelAsync();
        _ = LoadLargeAsync(tile);
    }

    // The strip selects the photo shown and scrolls it into view.
    private void FollowInStrip(PhotoTile tile)
    {
        _stripFollowing = true;
        try
        {
            Strip.SelectedItem = tile;
            Strip.UpdateLayout();
            Strip.ScrollIntoView(tile);
        }
        finally
        {
            _stripFollowing = false;
        }
    }

    // A click on a thumbnail shows that photo large.
    private void OnStripSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_stripFollowing || _largeTile is null) return;
        if (Strip.SelectedItem is not PhotoTile tile || ReferenceEquals(tile, _largeTile)) return;
        _largeTile = tile;
        ShowLargeTile();
    }

    // The arrow keys keep to the photo shown, whatever holds the focus: the
    // strip would otherwise move its own focus and the view's move would
    // come on top of it.
    private void OnStripPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Left or VirtualKey.Right)) return;
        MoveLarge(e.Key == VirtualKey.Left ? -1 : +1);
        e.Handled = true;
    }

    private bool IsInStrip(object? source)
    {
        for (DependencyObject? node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, Strip)) return true;
        }
        return false;
    }

    // A thumbnail is asked for when its container is realized, at the gallery's
    // size so the picture serves the gallery's tile too, and let go when the
    // container is recycled unless the gallery's tile holds it.
    private void OnStripContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is not PhotoTile tile) return;
        if (args.InRecycleQueue)
        {
            ReleaseUnlessInGallery(tile);
            return;
        }
        _ = tile.LoadThumbnailAsync(_host.Icons, PixelSize(TileWidth));
    }

    private void ReleaseUnlessInGallery(PhotoTile tile)
    {
        if (tile.Thumbnail is not null && Gallery.ContainerFromItem(tile) is null) tile.ReleaseThumbnail();
    }

    // The mark's buttons and sign show the mark of the photo shown.
    private void ShowLargeMark()
    {
        if (_largeTile is not { } tile) return;
        LargeKeepButton.IsChecked = tile.Mark == FileMark.Keep;
        LargeDeleteButton.IsChecked = tile.Mark == FileMark.Delete;
        LargeMarkSign.Visibility = tile.MarkVisibility;
        LargeMarkGlyph.Glyph = tile.MarkGlyph;
        string word = FoldersText.Get(tile.Mark == FileMark.Delete ? "Photos_Mark_Delete" : "Photos_Mark_Keep");
        LargeMarkWord.Text = word;
        AutomationProperties.SetName(LargeMarkSign, word);
    }

    // The buttons above the photo call the code of the keys; the toggle then
    // shows the mark the photo ended with, whatever the click did to it.
    private void OnLargeKeepClick(object sender, RoutedEventArgs e)
    {
        MarkSelection(FileMark.Keep);
        ShowLargeMark();
    }

    private void OnLargeDeleteClick(object sender, RoutedEventArgs e)
    {
        MarkSelection(FileMark.Delete);
        ShowLargeMark();
    }

    private async Task LoadLargeAsync(PhotoTile tile)
    {
        _largeLoading?.Cancel();
        var loading = new CancellationTokenSource();
        _largeLoading = loading;
        LargeImage.Source = null;
        StopPlayer();
        LargePlaceholder.Visibility = Visibility.Visible;
        if (tile.IsVideo) LoadPlayer(tile);

        double longer = Math.Max(LargeFrame.ActualWidth, LargeFrame.ActualHeight);
        if (longer <= 0) longer = 960;
        try
        {
            var image = await _host.Icons.GetThumbnailAsync(tile.Photo.Path, PixelSize(longer), loading.Token);
            if (loading.IsCancellationRequested || image is null) return;
            if (tile.IsVideo)
            {
                LargePlayer.PosterSource = image;
            }
            else
            {
                LargeImage.Source = image;
            }
            LargePlaceholder.Visibility = Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
        }
    }

    // The video is set on the player, paused. A file the player cannot open
    // says so itself in its frame, as any player does.
    private void LoadPlayer(PhotoTile tile)
    {
        LargePlayer.PosterSource = null;
        LargePlayer.Source = MediaSource.CreateFromUri(new Uri(tile.Photo.Path));
        LargePlayer.Visibility = Visibility.Visible;
    }

    // Playing stops with the video shown: going to another, back to the
    // gallery or to another folder never leaves a sound behind.
    private void StopPlayer()
    {
        if (LargePlayer.MediaPlayer is { } player) player.Pause();
        if (LargePlayer.Source is MediaSource source)
        {
            LargePlayer.Source = null;
            source.Dispose();
        }
        LargePlayer.PosterSource = null;
        LargePlayer.Visibility = Visibility.Collapsed;
    }

    private void LeaveLarge(bool restoreFocus)
    {
        if (_largeTile is not { } tile) return;
        _largeTile = null;
        _largeLoading?.Cancel();
        LargeImage.Source = null;
        StopPlayer();
        Large.Visibility = Visibility.Collapsed;
        Strip.ItemsSource = null;
        foreach (PhotoTile other in _all) ReleaseUnlessInGallery(other);
        ShownHost.Visibility = Visibility.Visible;
        if (!restoreFocus) return;

        ScrollTo(tile);
        _ = ShowPanelAsync();
        Shown.UpdateLayout();
        (ContainerOf(tile) as SelectorItem)?.Focus(FocusState.Programmatic);
    }

    // The placeholder keeps the 3:2 of the tiles, as large as the frame allows.
    private void OnLargeFrameSizeChanged(object sender, SizeChangedEventArgs e)
    {
        double width = Math.Min(e.NewSize.Width, e.NewSize.Height * 3 / 2);
        LargePlaceholder.Width = Math.Max(0, width);
        LargePlaceholder.Height = Math.Max(0, width * 2 / 3);
    }

    private void OnLeaveLargeClick(object sender, RoutedEventArgs e) => LeaveLarge(restoreFocus: true);

    private void OnPreviousClick(object sender, RoutedEventArgs e) => MoveLarge(-1);

    private void OnNextClick(object sender, RoutedEventArgs e) => MoveLarge(+1);
}
