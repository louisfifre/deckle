using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// The cells of a list row after its name: one per column the list shows,
// built from the columns the view hands over and each told of its row's
// changes. The row's template cannot say how many cells it has, since the
// person chooses them, so they are built here, once per change of columns, and
// the cells of a recycled row are handed another row, not rebuilt.
//
// A text cell is one TextBlock, NoWrap and cut by an ellipsis. The size is
// text, or in Sizes while a folder is not measured a grey shape of the text's
// height in the same cell; a size that is not known in the file tool is
// nothing. The share is a bar of one width and its percentage, grey until the
// total is known.
internal sealed class FileListCells : Grid
{
    private const double ShareBarWidth = 120;

    // Names of the row's properties that change what a cell shows; the icons
    // and thumbnails that come later change none.
    private static readonly HashSet<string> Relevant =
    [
        nameof(FileRow.Size), nameof(FileRow.SizePending), nameof(FileRow.SizePlaceholderVisibility),
        nameof(FileRow.SizeTextVisibility), nameof(FileRow.Warning), nameof(FileRow.WarningVisibility),
        nameof(FileRow.Share), nameof(FileRow.SharePercent), nameof(FileRow.SharePlaceholderVisibility),
        nameof(FileRow.ShareBarVisibility), nameof(FileRow.MarkWord), "Values",
    ];

    private readonly List<Action<FileRow>> _updates = [];
    private IReadOnlyList<ListColumn>? _built;
    private FileRow? _row;
    private bool _attached;

    public FileListCells()
    {
        Unloaded += (_, _) => Detach();
        // The view hands the row over as it realizes the container
        // (FilesView.OnContainerContentChanging); these two keep the cells right
        // where that has not come first, and when they come back into the tree.
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is FileRow row && OwnerColumns() is { } columns) Show(columns, row);
        };
        Loaded += (_, _) =>
        {
            if (DataContext is FileRow row && OwnerColumns() is { } columns) Show(columns, row);
        };
    }

    private IReadOnlyList<ListColumn>? OwnerColumns()
    {
        for (DependencyObject? d = this; d is not null; d = VisualTreeHelper.GetParent(d))
            if (d is IFileRowOwner owner) return owner.ColumnsNow;
        return null;
    }

    public FileRow? Row => _row;

    // Shows this row in these columns; the cells are built again only when the
    // columns are not the ones already built.
    public void Show(IReadOnlyList<ListColumn> columns, FileRow? row)
    {
        if (!ReferenceEquals(columns, _built)) Build(columns);
        if (!ReferenceEquals(row, _row) || (row is not null && !_attached))
        {
            Detach();
            _row = row;
            if (row is not null)
            {
                row.PropertyChanged += OnRowChanged;
                _attached = true;
            }
        }
        Refresh();
    }

    private void Detach()
    {
        if (_row is not null) _row.PropertyChanged -= OnRowChanged;
        _attached = false;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is { } name && Relevant.Contains(name)) Refresh();
    }

    private void Refresh()
    {
        if (_row is null) return;
        foreach (Action<FileRow> update in _updates) update(_row);
    }

    private void Build(IReadOnlyList<ListColumn> columns)
    {
        _built = columns;
        _updates.Clear();
        ListColumn.Layout(this, columns);
        for (int i = 0; i < columns.Count; i++)
        {
            FrameworkElement cell = columns[i].Id switch
            {
                ViewPropertyId.Size => SizeCell(),
                ListColumn.ShareId => ShareCell(),
                string id => TextCell(id, columns[i].RightAligned),
            };
            cell.Margin = new Thickness(12, 0, 0, 0);
            cell.VerticalAlignment = VerticalAlignment.Center;
            SetColumn(cell, i);
            Children.Add(cell);
        }
    }

    private FrameworkElement TextCell(string id, bool rightAligned)
    {
        TextBlock text = Caption();
        if (rightAligned) text.HorizontalAlignment = HorizontalAlignment.Right;
        _updates.Add(row => text.Text = row.ValueOf(id));
        return text;
    }

    private FrameworkElement SizeCell()
    {
        var cell = new Grid();
        var placeholder = new Border
        {
            Width = 48,
            Height = 12,
            HorizontalAlignment = HorizontalAlignment.Right,
            Style = StyleOf("CellPlaceholderStyle"),
        };
        var warning = new FontIcon
        {
            Glyph = "",
            FontSize = 12,
            Style = StyleOf("CellWarningStyle"),
        };
        TextBlock size = Caption();
        var shown = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { warning, size },
        };
        cell.Children.Add(placeholder);
        cell.Children.Add(shown);
        _updates.Add(row =>
        {
            placeholder.Visibility = row.SizePlaceholderVisibility;
            shown.Visibility = row.SizeTextVisibility;
            warning.Visibility = row.WarningVisibility;
            ToolTipService.SetToolTip(warning, row.Warning);
            size.Text = row.Size;
        });
        return cell;
    }

    private FrameworkElement ShareCell()
    {
        var cell = new Grid { ColumnSpacing = 8, Width = ListColumn.Of(ListColumn.ShareId).Width - 12 };
        cell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ShareBarWidth) });
        cell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var placeholder = new Border
        {
            Height = 12,
            Width = ShareBarWidth,
            HorizontalAlignment = HorizontalAlignment.Left,
            Style = StyleOf("CellPlaceholderStyle"),
        };
        var bar = new ProgressBar
        {
            Width = ShareBarWidth,
            Maximum = 1,
            Style = StyleOf("CellBarStyle"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(
            bar, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        TextBlock percent = Caption();
        percent.HorizontalAlignment = HorizontalAlignment.Right;
        SetColumn(percent, 1);
        cell.Children.Add(placeholder);
        cell.Children.Add(bar);
        cell.Children.Add(percent);
        _updates.Add(row =>
        {
            placeholder.Visibility = row.SharePlaceholderVisibility;
            bar.Visibility = row.ShareBarVisibility;
            bar.Value = row.Share;
            percent.Text = row.SharePercent;
        });
        return cell;
    }

    // The styles are the template's own (FilesView.xaml), so their theme
    // resources follow the theme, which brushes read here once would not.
    private TextBlock Caption() => new() { Style = StyleOf("CellTextStyle") };

    private Style StyleOf(string key) => (Style)Resources[key];
}
