using Deckle.Folders.Views;

namespace Deckle.Folders.App;

// The self-check's walk of the window's chrome and surfaces (dictation of 2
// December 2026), called from WalkFoldersAsync once the content bar is walked.
// Each step is a measure on the drawn window, not an image: the title bar draws
// no title text while the window keeps its title; Back, Forward, Up and Refresh
// are File Explorer's small subtle buttons; the content and the details panel
// are cards of one model with the same gap between them as around them; the
// bar's single-choice menus are radio items; a button of three dots stands at
// the right edge of its row, in the list, the large rows and the pane; and the
// bar's buttons give way to their glyphs in a narrow window. The window ends in
// the sample's root, in Files, details on, at the walk's size.
internal static partial class FoldersSelfCheck
{
    private const double SurfaceGap = 8;

    // The window's minimum width, in DIPs (FoldersWindow: PreferredMinimumWidth).
    private const int NarrowestWidth = 500;

    private static async Task WalkFoldersChromeAsync(FoldersWindow window, string sample)
    {
        await window.OpenPathForReviewAsync(sample);
        await window.ShowToolForReviewAsync("files");
        window.SetPaneOpenForReview(false);
        window.SetDetailsOnForReview(true);
        await window.SelectForReviewAsync("notes-2023.zip");
        ResizeFolders(window, FoldersDrawnWidth, FoldersDrawnHeight);
        await Task.Delay(400);

        // No title text in the header; the window's own title stays for the
        // taskbar and Alt+Tab.
        (string titleBar, string title) = window.TitlesForReview;
        RequireBar(titleBar.Length == 0, $"The title bar draws the text \"{titleBar}\"; it carries none.");
        RequireBar(title.Length > 0, "The window has no title for the taskbar and Alt+Tab.");

        // Back, Forward, Up and Refresh: File Explorer's size and spacing.
        NavButtonsReview buttons = window.NavButtonsForReview();
        RequireBar(buttons.Shown == 4, $"The top row shows {buttons.Shown} of Back, Forward, Up and Refresh, not 4, in the wide window.");
        RequireBar(buttons.LargestSide <= 32, $"A navigation button is {buttons.LargestSide} wide or high, over 32.");
        RequireBar(buttons.GlyphSize == 12, $"The navigation glyphs are {buttons.GlyphSize} high, not File Explorer's 12.");
        // Layout rounding lands each button on a whole physical pixel: at 125 %
        // the 2 DIP spacing is drawn as 3 px, measured 2.4 DIP.
        double scale = window.Content.XamlRoot?.RasterizationScale ?? 1.0;
        double gapBar = Math.Ceiling(2 * scale - 0.001) / scale + 0.001;
        RequireBar(buttons.LargestGap <= gapBar, $"The navigation buttons are {buttons.LargestGap} apart, over 2 rounded to the pixel ({gapBar}).");

        // The cards: the content and the details panel, one fill, one radius,
        // apart by the gap that frames them on the window's right and bottom
        // and that separates them from the pane.
        SurfacesReview surfaces = window.SurfacesForReview();
        if (surfaces.Details is not { } details) throw new InvalidOperationException("The details panel was not shown to measure its card.");
        RequireBar(Near(surfaces.Content.Right + SurfaceGap, details.Left), $"The content card ends at {surfaces.Content.Right} and the details card starts at {details.Left}, not {SurfaceGap} apart.");
        RequireBar(Near(surfaces.RootWidth - SurfaceGap, details.Right), $"The details card ends {surfaces.RootWidth - details.Right} from the window's right edge, not {SurfaceGap}.");
        RequireBar(Near(surfaces.RootHeight - SurfaceGap, details.Bottom) && Near(surfaces.RootHeight - SurfaceGap, surfaces.Content.Bottom),
            $"The cards end {surfaces.RootHeight - surfaces.Content.Bottom} and {surfaces.RootHeight - details.Bottom} from the window's bottom edge, not {SurfaceGap}.");
        if (surfaces.PaneRight is { } paneRight)
            RequireBar(Near(paneRight + SurfaceGap, surfaces.Content.Left), $"The content card starts {surfaces.Content.Left - paneRight} after the pane, not {SurfaceGap}.");
        RequireBar(surfaces.ContentFill == surfaces.DetailsFill && surfaces.ContentFill is { A: > 0 }, "The content and the details cards do not share one fill.");
        RequireBar(surfaces.ContentRadius == surfaces.DetailsRadius && surfaces.ContentRadius > 0, "The content and the details cards do not share one corner radius.");

        // The bar's single-choice menus are radio items, in one group each
        // (Sort has two: its key and its direction), with nothing else in them.
        foreach ((string menu, int radios, int others, int groups) in window.ChoiceMenusForReview)
        {
            RequireBar(radios > 0 && others == 0, $"The bar's {menu} menu holds {radios} radio items and {others} of another kind.");
            RequireBar(groups == (menu == "Sort" ? 2 : 1), $"The bar's {menu} menu draws {groups} radio groups.");
        }

        // The button of three dots at the right edge of its row, in the list
        // and in the large rows; and in the pane, 4 px from the item's edge.
        foreach (FileListDisplay display in new[] { FileListDisplay.List, FileListDisplay.LargeRows })
        {
            await FilesReview.ShowDisplayAsync(window, display);
            (double gap, double padding) = FilesReview.RowMenuGap(window, "notes-2023.zip");
            RequireBar(Math.Abs(gap - padding) <= 1, $"In {display}, the button of three dots ends {gap} from its row's right edge, not the row's padding of {padding}.");
        }
        await FilesReview.ShowDisplayAsync(window, FileListDisplay.List);
        window.SetPaneOpenForReview(true);
        await Task.Delay(400);
        double? paneGap = window.PaneMoreGapForReview(sample);
        window.SetPaneOpenForReview(false);
        RequireBar(paneGap is null or <= 6, $"The \"...\" of the folder in the pane stands {paneGap} from its item's right edge, over 6.");

        // The narrowest window, 500 (about as narrow as File Explorer goes): the
        // pane minimal, the bar's buttons as glyphs, Back and Up, the whole path
        // kept in the address (folded by its own "..."), the top row whole to the
        // details toggle, and the details panel, pressed open, laid over the
        // content rather than squeezing it.
        ResizeFolders(window, NarrowestWidth, FoldersDrawnHeight);
        await Task.Delay(400);
        RequireBar(window.PaneMinimalForReview, $"At {NarrowestWidth} the navigation pane is not the minimal one.");
        RequireBar(window.ContentBarCompactForReview, $"At {NarrowestWidth} the bar's buttons still show their words.");
        // Back and Up stay reachable in the smallest window.
        RequireBar(window.NavButtonsForReview().Shown == 2, $"At {NarrowestWidth} the top row does not hold Back and Up.");
        RequireBar(window.TopRowClearanceForReview() >= 0,
            $"At {NarrowestWidth} the top row runs {-window.TopRowClearanceForReview()} under the caption buttons: the details toggle is cut.");
        RequireBar(window.AddressShowsFullPathForReview, $"At {NarrowestWidth} the address no longer holds the whole path.");
        // The tools, search and the details toggle are folded into More, the
        // address keeps 120 at least, and nothing stands outside the window.
        RequireBar(window.MoreShownForReview, $"At {NarrowestWidth} the More button is not shown.");
        RequireBar(window.TopRowClippedForReview() is { Count: 0 },
            $"At {NarrowestWidth} the top row clips: {string.Join(", ", window.TopRowClippedForReview())}.");
        RequireBar(window.AddressWidthForReview >= 120, $"At {NarrowestWidth} the address is {window.AddressWidthForReview} wide, under 120.");
        RequireBar(window.MoreItemsForReview().Count >= 3, $"At {NarrowestWidth} the More menu holds {window.MoreItemsForReview().Count} items.");
        // The details toggle is reached through More: pressing its item opens the panel.
        RequireBar(await window.PressMoreDetailsForReviewAsync(), $"At {NarrowestWidth} the More menu has no usable details item.");
        await Task.Delay(400);
        (bool overlaid, bool shown) = window.DetailsPlaceForReview;
        RequireBar(shown && overlaid, $"At {NarrowestWidth} the details panel, open, did not lie over the content (shown {shown}, overlaid {overlaid}).");
        SurfacesReview narrowSurfaces = window.SurfacesForReview();
        RequireBar(narrowSurfaces.Details is { } narrowDetails && narrowDetails.Right <= narrowSurfaces.RootWidth + 0.5
            && narrowSurfaces.Content.Width >= 400,
            $"At {NarrowestWidth} the content card is {narrowSurfaces.Content.Width} wide with the details panel open.");
        window.SetDetailsOnForReview(false);
        // At 640, the narrow layout above the narrowest: the panel is beside the content.
        ResizeFolders(window, 640, FoldersDrawnHeight);
        await Task.Delay(400);
        RequireBar(window.ContentBarCompactForReview, "At 640 the bar's buttons still show their words.");
        RequireBar(window.NavButtonsForReview().Shown == 2, "At 640 the top row does not hold Back and Up.");
        RequireBar(window.AddressShowsFullPathForReview, "At 640 the address no longer holds the whole path.");
        window.SetDetailsOnForReview(false);
        ResizeFolders(window, FoldersDrawnWidth, FoldersDrawnHeight);
        await Task.Delay(400);
        RequireBar(!window.ContentBarCompactForReview, "At the walk's width, with no details panel, the bar's buttons show only their glyph.");
        window.SetDetailsOnForReview(true);
        await Task.Delay(300);
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) <= 1.5;
}
