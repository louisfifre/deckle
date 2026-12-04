using Deckle.Shell.WindowChrome;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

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

    private void OnBarRowSizeChanged(object sender, SizeChangedEventArgs e) => UpdateBarCompact();

    // The bar with its words, as it last measured while it had them: the
    // slot's own width is added to it, so the tool's commands are never cut
    // to leave the words room.
    private double _barWordsWidth;

    internal void UpdateBarCompact()
    {
        double row = BarRow.ActualWidth;
        if (row <= 0) return;
        if (!Bar.IsCompact && Bar.DesiredSize.Width > 0) _barWordsWidth = Bar.DesiredSize.Width;
        double slot = 0;
        if (BarCommands.Content is FrameworkElement commands && commands.Visibility == Visibility.Visible)
        {
            commands.Measure(new Windows.Foundation.Size(double.PositiveInfinity, BarRow.Height));
            slot = commands.DesiredSize.Width + BarCommands.Margin.Left + BarRow.ColumnSpacing;
            commands.InvalidateMeasure();
        }
        Bar.SetCompact(row < Math.Max(BarWordsFromWidth, _barWordsWidth + slot));
    }

    // Beside the content, or over it.
    private void ApplyDetailsPlace(bool overlay)
    {
        DetailsOverlaid = overlay;
        // Laid over, it starts in the content's column and spans both: left
        // in its Auto column, it kept the column 320 wide and the content shrank.
        Grid.SetColumn(DetailsPanel, overlay ? 0 : 1);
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
        FoldTopRow();

        if (narrow == _narrow) return;
        _narrow = narrow;
        UpdateDetailsPanel();
    }

    // The address keeps at least this much (the column's MinWidth in the XAML).
    private const double AddressMinWidth = 120;

    // The search button sits inside the address field and takes this much of
    // it; while it shows, the field's floor grows by it, so the path keeps the
    // same room as when search is folded into More.
    private const double SearchSlotWidth = 30;

    // Whether the tools, search and the details toggle are folded into More.
    private bool _topRowFolded;

    private void OnTopRowSizeChanged(object sender, SizeChangedEventArgs e) => FoldTopRow();

    // Folds the row's right side into the More button when Back, Up (and, when
    // shown, Forward and Refresh), the address at its floor and the tools
    // laid out whole no longer fit the row's width. Every width is measured
    // from the elements themselves (the tools' names, the buttons shown), so
    // no threshold is written down: it moves with the layout.
    private void FoldTopRow()
    {
        if (TopRow.ActualWidth <= 0) return;
        NavPanel.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        SetToolsFolded(false);
        ToolsPanel.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        double needed = NavPanel.DesiredSize.Width + AddressMinWidth + SearchSlotWidth + ToolsPanel.DesiredSize.Width + 2 * TopRow.ColumnSpacing;
        // The room is up to the caption buttons, not the row's own width: a
        // row whose content does not fit keeps the width of its content and
        // runs under them, so it never seemed short of room (self-check,
        // 2026-12-04: 110 under the buttons at 500).
        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1;
        double captionStart = RootGrid.ActualWidth - AppWindow.TitleBar.RightInset / scale;
        double left = TopRow.TransformToVisual(RootGrid).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
        bool fold = captionStart - left < needed;
        SetToolsFolded(fold);
        _topRowFolded = fold;
    }

    private void SetToolsFolded(bool folded)
    {
        Visibility whole = folded ? Visibility.Collapsed : Visibility.Visible;
        ToolButtons.Visibility = whole;
        ToolsDivider.Visibility = whole;
        DetailsToggle.Visibility = whole;
        SearchButton.Visibility = whole;
        TopRow.ColumnDefinitions[1].MinWidth = folded ? AddressMinWidth : AddressMinWidth + SearchSlotWidth;
        TopRowMore.Visibility = folded ? Visibility.Visible : Visibility.Collapsed;
    }

    // The menu holds what the row folded, by name, with the shortcut where
    // there is one; it is built on opening so it reads the state of the day.
    private void OnMoreFlyoutOpening(object? sender, object e)
    {
        MoreFlyout.Items.Clear();
        foreach (IFoldersTool tool in _tools)
        {
            ToggleButton button = _toolButtons[tool.Id];
            var item = new ToggleMenuFlyoutItem
            {
                Text = tool.Name,
                Icon = new FontIcon { Glyph = tool.Glyph },
                IsChecked = button.IsChecked == true,
                IsEnabled = button.IsEnabled,
            };
            item.Click += (_, _) => OnToolButtonClick(tool);
            MoreFlyout.Items.Add(item);
        }
        MoreFlyout.Items.Add(new MenuFlyoutSeparator());
        var search = new MenuFlyoutItem
        {
            Text = FoldersText.Get("Search"),
            Icon = new FontIcon { Glyph = "\uE721" },
            IsEnabled = SearchButton.IsEnabled,
        };
        search.Click += (_, _) => _ = OpenSearchAsync();
        MoreFlyout.Items.Add(search);
        var details = new ToggleMenuFlyoutItem
        {
            Text = FoldersText.Get("Details_Toggle"),
            Icon = new FontIcon { Glyph = "\uE90D" },
            KeyboardAcceleratorTextOverride = "Alt+Shift+P",
            IsChecked = DetailsToggle.IsChecked == true,
            IsEnabled = DetailsToggle.IsEnabled,
            Tag = MoreDetailsTag,
        };
        details.Click += OnMoreDetailsClick;
        MoreFlyout.Items.Add(details);
    }

    private const string MoreDetailsTag = "details";

    private void OnMoreDetailsClick(object sender, RoutedEventArgs e)
    {
        DetailsToggle.IsChecked = ((ToggleMenuFlyoutItem)sender).IsChecked;
        OnDetailsToggleClick(DetailsToggle, e);
    }
}
