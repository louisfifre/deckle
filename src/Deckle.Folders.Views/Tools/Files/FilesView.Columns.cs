using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal sealed partial class FilesView
{
    private IReadOnlyList<ListColumn> _columns = [];

    private IReadOnlyList<string> _largeIds = [];
    private IReadOnlyList<string> _listIds = [ViewPropertyId.Name];

    private readonly HashSet<FileRow> _realized = [];

    public IReadOnlyList<ListColumn> ColumnsNow => _columns;

    private void WatchViewProperties()
    {
        Loaded += (_, _) =>
        {
            FoldersToolCatalog.ViewProperties.Changed -= OnViewPropertiesChanged;
            FoldersToolCatalog.ViewProperties.Changed += OnViewPropertiesChanged;
            FoldersToolCatalog.ViewProperties.HideExtensionsChanged -= OnHideExtensionsChanged;
            FoldersToolCatalog.ViewProperties.HideExtensionsChanged += OnHideExtensionsChanged;
            SyncViewProperties();
        };
        Unloaded += (_, _) =>
        {
            FoldersToolCatalog.ViewProperties.Changed -= OnViewPropertiesChanged;
            FoldersToolCatalog.ViewProperties.HideExtensionsChanged -= OnHideExtensionsChanged;
        };
    }

    private void OnHideExtensionsChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        bool hide = FoldersToolCatalog.ViewProperties.HideExtensions;
        foreach (FileRow row in _all) row.SetHideExtension(hide);
    });

    private void OnViewPropertiesChanged(PropertyView view) => DispatcherQueue.TryEnqueue(SyncViewProperties);

    internal void SyncViewProperties()
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        HashSet<string> offered = [.. ViewProperties.Offered(FoldersToolCatalog.ItemProperties)];
        string[] list = [.. choice.Of(PropertyView.List).Where(i => i == ViewPropertyId.Name || offered.Contains(i))];
        string[] large = [.. choice.Of(PropertyView.LargeRows).Where(offered.Contains)];

        IReadOnlyList<ListColumn> columns = ListColumn.For(list, _measuring);
        bool columnsChanged = !columns.SequenceEqual(_columns);
        bool largeChanged = !large.SequenceEqual(_largeIds);
        _listIds = list;
        if (columnsChanged)
        {
            _columns = columns;
            BuildHeadings();
            foreach (FileListCells cells in All<FileListCells>(Rows)) cells.Show(_columns, cells.Row);
        }
        if (largeChanged)
        {
            _largeIds = large;
            foreach (FileRow row in _all) row.SetLineProperties(_largeIds);
        }
        if (columnsChanged || largeChanged) foreach (FileRow row in _realized.ToArray()) EnsureStored(row);
    }

    private void BuildHeadings() => ListColumn.BuildHeadings(HeaderCells, _columns);

    private void OnHeaderContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        MenuFlyout menu = BuildColumnsMenu();
        if (e.TryGetPosition(sender, out Windows.Foundation.Point position))
            menu.ShowAt(sender, new FlyoutShowOptions { Position = position });
        else
            menu.ShowAt((FrameworkElement)sender);
        e.Handled = true;
    }

    internal MenuFlyout BuildColumnsMenu() => ListColumn.BuildMenu(ChooseListProperty);

    internal void ChooseListProperty(string id, bool shown)
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        if (shown) choice.Add(PropertyView.List, id);
        else choice.Remove(PropertyView.List, id);
        SyncViewProperties();
    }

    private bool ShowsStoredProperty() => Display switch
    {
        FileListDisplay.List => _listIds.Any(FileRowStored.IsStoredProperty),
        FileListDisplay.LargeRows => _largeIds.Any(FileRowStored.IsStoredProperty),
        _ => false,
    };

    private void EnsureStored(FileRow row)
    {
        if (ShowsStoredProperty()) FileRowStored.Ensure(row);
    }

    internal IReadOnlyList<string> HeadingsForReview =>
        [.. All<TextBlock>(Header).Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text)];

    internal bool HeadingsShownForReview => Header.Visibility == Visibility.Visible;

    internal IReadOnlyList<string>? CellTextsForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return null;
        ListViewBase items = ItemsOf(Display);
        items.ScrollIntoView(row);
        items.UpdateLayout();
        if (items.ContainerFromItem(row) is not DependencyObject container) return null;
        return [.. All<FileListCells>(container).SelectMany(c => All<TextBlock>(c)).Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text)];
    }

    internal string? ValueForReview(string name, string id) =>
        _all.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase))?.ValueOf(id);

    internal (string Text, bool NoWrap, bool Ellipsis)? LineForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return null;
        ListViewBase items = ItemsOf(Display);
        items.ScrollIntoView(row);
        items.UpdateLayout();
        if (items.ContainerFromItem(row) is not DependencyObject container) return null;
        TextBlock? line = All<TextBlock>(container).FirstOrDefault(t => t.Visibility == Visibility.Visible && t.Text == row.Line && t.Text != row.Name);
        return line is null ? null : (line.Text, line.TextWrapping == TextWrapping.NoWrap, line.TextTrimming == TextTrimming.CharacterEllipsis);
    }

    internal IReadOnlyList<(string Text, bool IsChecked, bool IsEnabled)> ColumnsMenuForReview =>
        [.. BuildColumnsMenu().Items.OfType<ToggleMenuFlyoutItem>().Select(i => (i.Text, i.IsChecked, i.IsEnabled))];
}
