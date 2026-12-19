using Deckle.Shell.WindowChrome;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    private const double ToolNamesFromWidth = 1008;

    private const double NarrowBelowWidth = NavigationPane.DefaultDockedFromWidth;

    private const double DetailsOverlayBelowWidth = 600;

    private readonly List<TextBlock> _toolNames = [];

    private IconSource? _titleIcon;

    private bool _narrow;

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e) => ApplyWidth(e.NewSize.Width);

    private const double BarWordsFromWidth = 720;

    private void OnBarRowSizeChanged(object sender, SizeChangedEventArgs e) => UpdateBarCompact();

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

    private void ApplyDetailsPlace(bool overlay)
    {
        DetailsOverlaid = overlay;
        Grid.SetColumn(DetailsPanel, overlay ? 0 : 1);
        Grid.SetColumnSpan(DetailsPanel, overlay ? 2 : 1);
        DetailsPanel.HorizontalAlignment = overlay ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        DetailsPanel.Margin = overlay ? new Thickness(0) : new Thickness(8, 0, 0, 0);
        if (overlay) DetailsPanel.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SolidBackgroundFillColorBaseBrush"];
        else DetailsPanel.ClearValue(Border.BackgroundProperty);
    }

    internal bool DetailsOverlaid { get; private set; }

    private void ApplyWidth(double width)
    {
        bool narrow = width < NarrowBelowWidth;
        _titleIcon ??= AppTitleBar.IconSource;
        AppTitleBar.IconSource = narrow ? null : _titleIcon;
        Visibility names = width >= ToolNamesFromWidth ? Visibility.Visible : Visibility.Collapsed;
        foreach (TextBlock name in _toolNames) name.Visibility = names;

        Visibility wide = narrow ? Visibility.Collapsed : Visibility.Visible;
        ForwardButton.Visibility = wide;
        RefreshButton.Visibility = wide;

        ApplyDetailsPlace(width < DetailsOverlayBelowWidth);
        FoldTopRow();

        if (narrow == _narrow) return;
        _narrow = narrow;
        UpdateDetailsPanel();
    }

    private const double AddressMinWidth = 120;

    private const double SearchSlotWidth = 30;

    private bool _topRowFolded;

    private void OnTopRowSizeChanged(object sender, SizeChangedEventArgs e) => FoldTopRow();

    private void FoldTopRow()
    {
        if (TopRow.ActualWidth <= 0) return;
        NavPanel.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        SetToolsFolded(false);
        ToolsPanel.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        double needed = NavPanel.DesiredSize.Width + AddressMinWidth + SearchSlotWidth + ToolsPanel.DesiredSize.Width + 2 * TopRow.ColumnSpacing;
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
