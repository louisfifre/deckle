using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Core;
using Windows.System;

namespace Deckle.Folders.Views;

internal sealed partial class PhotosView
{
    private PhotoTile? _largeTile;
    private CancellationTokenSource? _largeLoading;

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

    private void OnStripSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_stripFollowing || _largeTile is null) return;
        if (Strip.SelectedItem is not PhotoTile tile || ReferenceEquals(tile, _largeTile)) return;
        _largeTile = tile;
        ShowLargeTile();
    }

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

    private void LoadPlayer(PhotoTile tile)
    {
        LargePlayer.PosterSource = null;
        LargePlayer.Source = MediaSource.CreateFromUri(new Uri(tile.Photo.Path));
        LargePlayer.Visibility = Visibility.Visible;
    }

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
