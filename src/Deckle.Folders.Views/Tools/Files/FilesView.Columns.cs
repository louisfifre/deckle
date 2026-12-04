using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// The properties the person chose for the list (its columns after Name) and
// for the large rows (the line under the name), each kept by ViewProperties in
// every folder and across restarts (spec, "Looking at files" 1 to 3).
//
// The list starts with Name alone. A right click, the menu key or Shift+F10 on
// the headings opens a menu of every property, as File Explorer's; ticking one
// adds its column at the end and unticking takes it off. Name is ticked and
// cannot be unticked. Sizes keeps its Size and Share columns, its own, and
// adds the chosen ones after them.
//
// The values the listing already holds (date, type, size, mark) show at once;
// those the property store holds (Tags, Description, the person's own) are
// read for the rows on screen only, off the UI thread, like the icons are.
internal sealed partial class FilesView
{
    // The columns after Name that the list shows now.
    private IReadOnlyList<ListColumn> _columns = [];

    // The ids of the large rows' line.
    private IReadOnlyList<string> _largeIds = [];
    private IReadOnlyList<string> _listIds = [ViewPropertyId.Name];

    // The rows a display has realized a container for.
    private readonly HashSet<FileRow> _realized = [];

    internal IReadOnlyList<ListColumn> ColumnsNow => _columns;

    // Listens while the view is in the window: the choice belongs to the process.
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

    // The gallery's names follow the option at once, on the rows already read.
    private void OnHideExtensionsChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        bool hide = FoldersToolCatalog.ViewProperties.HideExtensions;
        foreach (FileRow row in _all) row.SetHideExtension(hide);
    });

    private void OnViewPropertiesChanged(PropertyView view) => DispatcherQueue.TryEnqueue(SyncViewProperties);

    // Reads the choice again and brings the headings, the cells and the lines
    // to it. Called when the view starts, when it is shown and when the choice
    // changes; a choice that is the one shown changes nothing.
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

    private void BuildHeadings()
    {
        ListColumn.Layout(HeaderCells, _columns);
        var style = (Style)Resources["ListCellTextStyle"];
        for (int i = 0; i < _columns.Count; i++)
        {
            var label = new TextBlock
            {
                Text = ListColumn.NameOf(_columns[i].Id),
                Style = style,
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = _columns[i].RightAligned ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            };
            Grid.SetColumn(label, i);
            HeaderCells.Children.Add(label);
        }
    }

    // ── The menu of the headings ──────────────────────────────────────────

    private void OnHeaderContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        MenuFlyout menu = BuildColumnsMenu();
        if (e.TryGetPosition(sender, out Windows.Foundation.Point position))
            menu.ShowAt(sender, new FlyoutShowOptions { Position = position });
        else
            menu.ShowAt((FrameworkElement)sender);
        e.Handled = true;
    }

    // Every property, as a toggle: Name first, ticked and out of reach, then
    // the ones a view can show, ticked when the list shows them.
    internal MenuFlyout BuildColumnsMenu()
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        var menu = new MenuFlyout();
        menu.Items.Add(new ToggleMenuFlyoutItem
        {
            Text = ListColumn.NameOf(ViewPropertyId.Name),
            IsChecked = true,
            IsEnabled = false,
        });
        foreach (string id in ViewProperties.Offered(FoldersToolCatalog.ItemProperties))
        {
            string chosen = id;
            var item = new ToggleMenuFlyoutItem
            {
                Text = ListColumn.NameOf(id),
                IsChecked = choice.Shows(PropertyView.List, id),
            };
            item.Click += (_, _) => ChooseListProperty(chosen, item.IsChecked);
            menu.Items.Add(item);
        }
        return menu;
    }

    // What a ticked or unticked property of the menu calls: the choice is
    // saved and the headings and the rows follow (OnViewPropertiesChanged).
    internal void ChooseListProperty(string id, bool shown)
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        if (shown) choice.Add(PropertyView.List, id);
        else choice.Remove(PropertyView.List, id);
        // Now, not when the store's event is dispatched, so the caller sees it.
        SyncViewProperties();
    }

    // ── What the property store holds ─────────────────────────────────────

    private static bool IsStoredProperty(string id) =>
        id is not (ViewPropertyId.Name or ViewPropertyId.Modified or ViewPropertyId.Type or ViewPropertyId.Size
            or ItemProperty.MarkId or ListColumn.ShareId);

    private bool ShowsStoredProperty() => Display switch
    {
        FileListDisplay.List => _listIds.Any(IsStoredProperty),
        FileListDisplay.LargeRows => _largeIds.Any(IsStoredProperty),
        _ => false,
    };

    // Reads what the store holds of the row when a display shows one of it and
    // it was not read since the row last changed.
    private void EnsureStored(FileRow row)
    {
        if (row.StoredRead || row.StoredRequested == row.StoredGeneration || !ShowsStoredProperty()) return;
        _ = ReadStoredAsync(row);
    }

    private async Task ReadStoredAsync(FileRow row)
    {
        int generation = row.StoredGeneration;
        row.StoredRequested = generation;
        string path = row.Entry.Path;
        try
        {
            Dictionary<string, string> values = await Task.Run(() => StoredTexts(path));
            row.SetStored(values, generation);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The row shows nothing for these; the next change of the item reads again.
            row.SetStored([], generation);
        }
    }

    // One line of text per property, as a cell and the large rows' line show
    // it: a description on one line, the labels joined by a comma.
    private static Dictionary<string, string> StoredTexts(string path)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (ItemPropertyValue value in FoldersToolCatalog.ItemProperties.Read(path).SelectMany(g => g.Properties))
        {
            if (value.Property.Kind == PropertyKind.Mark) continue;
            texts[value.Property.Id] = value.Property.Kind == PropertyKind.Text
                ? string.Join(' ', (value.Text ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                : string.Join(", ", value.Labels);
        }
        return texts;
    }

    // ── What the self-check drives ────────────────────────────────────────

    // The headings as the header draws them: Name, then each column's.
    internal IReadOnlyList<string> HeadingsForReview =>
        [.. All<TextBlock>(Header).Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text)];

    internal bool HeadingsShownForReview => Header.Visibility == Visibility.Visible;

    // The texts of the cells the list's row of that name has on screen after
    // its name; null when the row is not in the folder or not on screen.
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

    // The line under the name the large rows' row of that name draws on
    // screen, with how it is drawn; null when the row is not on screen.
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

    // The toggles of the headings' menu: its text, whether it is ticked and
    // whether it can be pressed.
    internal IReadOnlyList<(string Text, bool IsChecked, bool IsEnabled)> ColumnsMenuForReview =>
        [.. BuildColumnsMenu().Items.OfType<ToggleMenuFlyoutItem>().Select(i => (i.Text, i.IsChecked, i.IsEnabled))];
}
