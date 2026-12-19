using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    public bool PaneOpenForReview => Nav.IsPaneOpen;

    public (string TitleBar, string Window) TitlesForReview => (AppTitleBar.Title ?? "", AppWindow.Title);

    public NavButtonsReview NavButtonsForReview()
    {
        Button[] shown = [.. new[] { BackButton, ForwardButton, UpButton, RefreshButton }.Where(b => b.Visibility == Visibility.Visible && b.ActualWidth > 0)];
        double[] gaps =
        [
            .. shown.Zip(shown.Skip(1), (a, b) =>
                b.TransformToVisual(a).TransformPoint(new Windows.Foundation.Point(0, 0)).X - a.ActualWidth),
        ];
        return new NavButtonsReview(
            shown.Length,
            shown.Length == 0 ? 0 : shown.Max(b => Math.Max(b.ActualWidth, b.ActualHeight)),
            shown.Select(b => (b.Content as FontIcon)?.FontSize ?? 0).DefaultIfEmpty(0).Max(),
            gaps.DefaultIfEmpty(0).Max());
    }

    public SurfacesReview SurfacesForReview()
    {
        Windows.Foundation.Rect Box(FrameworkElement e) =>
            e.TransformToVisual(RootGrid).TransformBounds(new Windows.Foundation.Rect(0, 0, e.ActualWidth, e.ActualHeight));
        Windows.Foundation.Rect? details = DetailsPanel.Visibility == Visibility.Visible && DetailsPanel.ActualWidth > 0 ? Box(DetailsPanel) : null;
        double paneWidth = Nav.PaneDisplayMode == NavigationViewPaneDisplayMode.Left
            ? (Nav.IsPaneOpen ? Nav.OpenPaneLength : Nav.CompactPaneLength)
            : -1;
        static Windows.UI.Color? Fill(Border b) => (b.Background as SolidColorBrush)?.Color;
        return new SurfacesReview(
            Box(ContentCard), details,
            RootGrid.ActualWidth, RootGrid.ActualHeight,
            paneWidth < 0 ? null : paneWidth + Box(Nav).X,
            Fill(ContentCard), details is null ? null : Fill(DetailsPanel),
            ContentCard.CornerRadius.TopLeft, DetailsPanel.CornerRadius.TopLeft);
    }

    public bool OpenMenusHaveFillForReview() => OpenMenuPresenters().All(p => HasFill(p.Background));

    public int OpenPresentersForReview => OpenMenuPresenters().Count;

    private static bool HasFill(Brush? brush) => brush switch
    {
        null => false,
        SolidColorBrush solid => solid.Color.A > 0,
        _ => true,
    };

    public double? PaneMoreGapForReview(string path)
    {
        FolderItem? parts = _folderItems.FirstOrDefault(p => FolderPaths.Comparer.Equals(p.Folder.Path, path));
        if (parts is null || !Nav.IsPaneOpen || parts.Item.ActualWidth <= 0 || parts.More.ActualWidth <= 0) return null;
        Windows.Foundation.Rect more = parts.More.TransformToVisual(parts.Item)
            .TransformBounds(new Windows.Foundation.Rect(0, 0, parts.More.ActualWidth, parts.More.ActualHeight));
        return parts.Item.ActualWidth - more.Right;
    }

    public bool PaneMinimalForReview => Nav.PaneDisplayMode == NavigationViewPaneDisplayMode.LeftMinimal;

    public double TopRowClearanceForReview()
    {
        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1;
        double captionStart = RootGrid.ActualWidth - AppWindow.TitleBar.RightInset / scale;
        FrameworkElement last = _topRowFolded ? TopRowMore : DetailsToggle;
        double right = last.TransformToVisual(RootGrid)
            .TransformBounds(new Windows.Foundation.Rect(0, 0, last.ActualWidth, last.ActualHeight)).Right;
        return captionStart - right;
    }

    public bool MoreFoldedForReview => _topRowFolded;
    public bool MoreShownForReview => TopRowMore.Visibility == Visibility.Visible && TopRowMore.ActualWidth > 0;

    public IReadOnlyList<string> TopRowClippedForReview()
    {
        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1;
        double captionStart = RootGrid.ActualWidth - AppWindow.TitleBar.RightInset / scale;
        List<string> clipped = [];
        foreach (FrameworkElement e in new FrameworkElement[]
                 { BackButton, ForwardButton, UpButton, RefreshButton, Address, SearchButton, ToolButtons, DetailsToggle, TopRowMore })
        {
            if (e.Visibility != Visibility.Visible || e.ActualWidth <= 0) continue;
            Windows.Foundation.Rect r = e.TransformToVisual(RootGrid).TransformBounds(new Windows.Foundation.Rect(0, 0, e.ActualWidth, e.ActualHeight));
            if (r.Left < -0.5 || r.Right > captionStart + 0.5) clipped.Add(e.Name);
        }
        return clipped;
    }

    public double AddressWidthForReview => TopRow.ColumnDefinitions[1].ActualWidth;

    public async Task<bool> PressMoreDetailsForReviewAsync()
    {
        OnMoreFlyoutOpening(null, EventArgs.Empty);
        await Task.Delay(100);
        ToggleMenuFlyoutItem? item = MoreFlyout.Items.OfType<ToggleMenuFlyoutItem>().FirstOrDefault(i => Equals(i.Tag, MoreDetailsTag));
        if (item is null || !item.IsEnabled) return false;
        item.IsChecked = !item.IsChecked;
        OnMoreDetailsClick(item, new RoutedEventArgs());
        return true;
    }

    public IReadOnlyList<string> MoreItemsForReview()
    {
        OnMoreFlyoutOpening(null, EventArgs.Empty);
        return [.. MoreFlyout.Items.OfType<MenuFlyoutItem>().Select(i => i.Text)];
    }

    public (bool Overlaid, bool Shown) DetailsPlaceForReview => (DetailsOverlaid, DetailsPanel.Visibility == Visibility.Visible);

    public bool ContentBarCompactForReview => Bar.IsCompact;
}

public sealed record NavButtonsReview(int Shown, double LargestSide, double GlyphSize, double LargestGap);

public sealed record SurfacesReview(
    Windows.Foundation.Rect Content, Windows.Foundation.Rect? Details, double RootWidth, double RootHeight,
    double? PaneRight, Windows.UI.Color? ContentFill, Windows.UI.Color? DetailsFill,
    double ContentRadius, double DetailsRadius);
