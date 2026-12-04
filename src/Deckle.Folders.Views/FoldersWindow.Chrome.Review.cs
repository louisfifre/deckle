using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// What the self-check reads of the window's chrome and its surfaces: the title
// bar's text, the buttons of the top row, the cards the content and the details
// panel stand on, the gaps between them, the fill of the menus that are open,
// and the place of the "..." in the pane. Each is a measure taken on the drawn
// tree, so a step can assert the look it was asked to have.
public sealed partial class FoldersWindow
{
    public bool PaneOpenForReview => Nav.IsPaneOpen;

    // The title text the title bar draws, and the window's own title (the
    // taskbar's and Alt+Tab's). The first is empty and the second is not.
    public (string TitleBar, string Window) TitlesForReview => (AppTitleBar.Title ?? "", AppWindow.Title);

    // The four buttons Back, Forward, Up and Refresh as drawn: the side of
    // each, its glyph's size, and the gap between one and the next. Only the
    // buttons that show are measured.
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

    // The cards of the window as drawn, in the root's coordinates: the content
    // card, the details panel when it shows, and what each stands on.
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

    // True while every menu or flyout open in the window has a fill of its
    // own: a presenter whose background is neither empty nor fully transparent.
    // Nothing open is true as well; OpenPresentersForReview says how many.
    public bool OpenMenusHaveFillForReview() => OpenMenuPresenters().All(p => HasFill(p.Background));

    public int OpenPresentersForReview => OpenMenuPresenters().Count;

    private static bool HasFill(Brush? brush) => brush switch
    {
        null => false,
        SolidColorBrush solid => solid.Color.A > 0,
        _ => true, // an acrylic or any other brush paints
    };

    // How far the "..." of the pane's item for that folder stands from the
    // item's right edge; null when the pane has no such item drawn.
    public double? PaneMoreGapForReview(string path)
    {
        FolderItem? parts = _folderItems.FirstOrDefault(p => FolderPaths.Comparer.Equals(p.Folder.Path, path));
        if (parts is null || !Nav.IsPaneOpen || parts.Item.ActualWidth <= 0 || parts.More.ActualWidth <= 0) return null;
        Windows.Foundation.Rect more = parts.More.TransformToVisual(parts.Item)
            .TransformBounds(new Windows.Foundation.Rect(0, 0, parts.More.ActualWidth, parts.More.ActualHeight));
        return parts.Item.ActualWidth - more.Right;
    }

    // Whether the navigation pane is the minimal one (opened over the page).
    public bool PaneMinimalForReview => Nav.PaneDisplayMode == NavigationViewPaneDisplayMode.LeftMinimal;

    // How far the details toggle's right edge stands left of the caption
    // buttons' strip, in DIPs: negative when the top row runs under them.
    public double TopRowClearanceForReview()
    {
        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1;
        double captionStart = RootGrid.ActualWidth - AppWindow.TitleBar.RightInset / scale;
        double right = DetailsToggle.TransformToVisual(RootGrid)
            .TransformBounds(new Windows.Foundation.Rect(0, 0, DetailsToggle.ActualWidth, DetailsToggle.ActualHeight)).Right;
        return captionStart - right;
    }

    // Whether the details panel, when it shows, lies over the content, and
    // whether it shows.
    public (bool Overlaid, bool Shown) DetailsPlaceForReview => (DetailsOverlaid, DetailsPanel.Visibility == Visibility.Visible);

    // The content bar's buttons as drawn: whether they show only their glyph.
    public bool ContentBarCompactForReview => Bar.IsCompact;
}

public sealed record NavButtonsReview(int Shown, double LargestSide, double GlyphSize, double LargestGap);

public sealed record SurfacesReview(
    Windows.Foundation.Rect Content, Windows.Foundation.Rect? Details, double RootWidth, double RootHeight,
    double? PaneRight, Windows.UI.Color? ContentFill, Windows.UI.Color? DetailsFill,
    double ContentRadius, double DetailsRadius);
