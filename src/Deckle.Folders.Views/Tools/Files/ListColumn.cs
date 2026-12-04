using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

// One column of the list after Name: a property, or Sizes' share. The width
// holds the 12 px that separate it from the column before.
internal sealed record ListColumn(string Id, double Width, bool RightAligned = false)
{
    // Sizes' own second column, not a property of the person's choice.
    public const string ShareId = "share";

    private const double ShareWidth = 188;

    public static ListColumn Of(string id) => id switch
    {
        ViewPropertyId.Modified => new(id, 104),
        ViewPropertyId.Type => new(id, 128),
        ViewPropertyId.Size => new(id, 88, RightAligned: true),
        ItemProperty.MarkId => new(id, 88),
        ItemProperty.DescriptionId => new(id, 256),
        ShareId => new(id, ShareWidth),
        _ => new(id, 176),
    };

    // The columns after Name: the properties chosen for the list, in order.
    // Sizes shows its own Size and Share first, always, then the chosen ones
    // (Size is not shown twice).
    public static IReadOnlyList<ListColumn> For(IEnumerable<string> chosen, bool measuring)
    {
        IEnumerable<string> ids = chosen.Where(i => i != ViewPropertyId.Name);
        if (measuring) ids = [ViewPropertyId.Size, ShareId, .. ids.Where(i => i != ViewPropertyId.Size)];
        return [.. ids.Select(Of)];
    }

    // The name a person reads for a property id: the catalog's for the
    // properties the app defines, the property's own for one of theirs.
    public static string NameOf(string id) => id switch
    {
        ViewPropertyId.Name => FoldersText.Get("FilesHeaderName.Text"),
        ViewPropertyId.Modified => FoldersText.Get("Property_Modified"),
        ViewPropertyId.Type => FoldersText.Get("Property_Type"),
        ViewPropertyId.Size => FoldersText.Get("Property_Size"),
        ItemProperty.MarkId => FoldersText.Get("Property_Mark"),
        ItemProperty.TagsId => FoldersText.Get("Property_Tags"),
        ItemProperty.DescriptionId => FoldersText.Get("Property_Description"),
        ShareId => FoldersText.Get("FilesHeaderShare.Text"),
        _ => FoldersToolCatalog.ItemProperties.Properties().FirstOrDefault(p => p.Id == id)?.Name ?? id,
    };

    // The grid of widths the header and each row share, so a label stands
    // over its column.
    public static void Layout(Grid grid, IReadOnlyList<ListColumn> columns)
    {
        grid.Children.Clear();
        grid.ColumnDefinitions.Clear();
        foreach (ListColumn column in columns)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(column.Width) });
    }

    // The headings over the columns, one label each, on the widths of the rows'
    // cells (the file tool's header and Media's).
    public static void BuildHeadings(Grid cells, IReadOnlyList<ListColumn> columns)
    {
        Layout(cells, columns);
        Style style = FileRowTemplates.CellTextStyle;
        for (int i = 0; i < columns.Count; i++)
        {
            var label = new TextBlock
            {
                Text = NameOf(columns[i].Id),
                Style = style,
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = columns[i].RightAligned ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            };
            Grid.SetColumn(label, i);
            cells.Children.Add(label);
        }
    }

    // The menu of the headings: every property, as a toggle. Name first,
    // ticked and out of reach, then the ones a view can show, ticked when the
    // list shows them; a toggle calls choose with the property and its state.
    public static MenuFlyout BuildMenu(Action<string, bool> choose)
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        var menu = new MenuFlyout();
        menu.Items.Add(new ToggleMenuFlyoutItem
        {
            Text = NameOf(ViewPropertyId.Name),
            IsChecked = true,
            IsEnabled = false,
        });
        foreach (string id in ViewProperties.Offered(FoldersToolCatalog.ItemProperties))
        {
            string chosen = id;
            var item = new ToggleMenuFlyoutItem
            {
                Text = NameOf(id),
                IsChecked = choice.Shows(PropertyView.List, id),
            };
            item.Click += (_, _) => choose(chosen, item.IsChecked);
            menu.Items.Add(item);
        }
        return menu;
    }
}
