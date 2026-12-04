using Deckle.Shell.WindowChrome;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

// What the window's width changes in the top row and the details panel. The
// navigation pane follows the width by itself (NavigationPane docks it from
// 641 and lays it over the page below); this file applies the rest from one
// handler on the root grid, with the breakpoints Windows draws its own pages
// at, in DIPs of the window's content width.
public sealed partial class FoldersWindow
{
    // NavigationView's ExpandedModeThresholdWidth: from here the tools show
    // their names beside their glyphs, below only the glyphs.
    private const double ToolNamesFromWidth = 1008;

    // NavigationView's CompactModeThresholdWidth, the width NavigationPane
    // docks from: below it the window is the narrow layout.
    private const double NarrowBelowWidth = NavigationPane.DefaultDockedFromWidth;

    // Below this width the details panel, which keeps its 320, would leave the
    // content under 260: it is laid over the content's right side instead, on
    // a solid fill, as a panel of File Explorer's narrow window is.
    private const double DetailsOverlayBelowWidth = 600;

    // The title bar carries no title text (FoldersWindow.xaml); its icon is
    // hidden in the narrow layout, below.

    // The tools' names, hidden while the glyphs stand alone.
    private readonly List<TextBlock> _toolNames = [];

    // The title bar keeps a strip free of Content before the caption buttons,
    // TitleBarMinDragRegionWidth (48) in WinAppSDK's generic.xaml, so the
    // window can always be dragged. In the narrow layout that strip is room
    // the address field lacks, but the template reads the value once, when it
    // applies, and reaching into its numbered columns to change it would break
    // at the next WinUI update: Windows' value stays.

    // The app icon as ApplyChrome set it, put back when the window widens.
    private IconSource? _titleIcon;

    // Whether the window is below NarrowBelowWidth. It changes what the details
    // toggle shows (FoldersWindow.Tools.cs), so UpdateDetailsPanel reads it.
    private bool _narrow;

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e) => ApplyWidth(e.NewSize.Width);

    // The content bar's four buttons say their choice in words while the bar
    // has room, and show only their glyph below this width of the bar's row (a
    // DIP count of the row, not of the window: the details panel takes its
    // 320 from the centre). With the words, View, Sort, Filter and Group
    // measure about 480; the row also holds "Apply marks…" and the tool's own
    // commands, which make the 720.
    private const double BarWordsFromWidth = 720;

    private void OnBarRowSizeChanged(object sender, SizeChangedEventArgs e) =>
        Bar.SetCompact(e.NewSize.Width < BarWordsFromWidth);

    // Beside the content, or over it.
    private void ApplyDetailsPlace(bool overlay)
    {
        DetailsOverlaid = overlay;
        Grid.SetColumnSpan(DetailsPanel, overlay ? 2 : 1);
        DetailsPanel.HorizontalAlignment = overlay ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        DetailsPanel.Margin = overlay ? new Thickness(0) : new Thickness(8, 0, 0, 0);
        if (overlay) DetailsPanel.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SolidBackgroundFillColorBaseBrush"];
        else DetailsPanel.ClearValue(Border.BackgroundProperty);
    }

    // Whether the details panel lies over the content now (the self-check reads it).
    internal bool DetailsOverlaid { get; private set; }

    // Everything is derived from the width alone, so going back to a width
    // gives back what it showed there.
    private void ApplyWidth(double width)
    {
        bool narrow = width < NarrowBelowWidth;
        _titleIcon ??= AppTitleBar.IconSource;
        AppTitleBar.IconSource = narrow ? null : _titleIcon;
        Visibility names = width >= ToolNamesFromWidth ? Visibility.Visible : Visibility.Collapsed;
        foreach (TextBlock name in _toolNames) name.Visibility = names;

        // F5 and Alt+Right still work: the accelerators belong to the root.
        Visibility wide = narrow ? Visibility.Collapsed : Visibility.Visible;
        ForwardButton.Visibility = wide;
        RefreshButton.Visibility = wide;

        ApplyDetailsPlace(width < DetailsOverlayBelowWidth);

        if (narrow == _narrow) return;
        _narrow = narrow;
        UpdateDetailsPanel();
    }
}
