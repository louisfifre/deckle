using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// What the details panel holds for an item of the map (board 12.8a; spec,
// Picturing what a folder holds, 6 and 7): what it is and where, then three
// sections apart: its Header (only when the file has one), its Measures, and
// last its Links, with a toggle between the small graph (Picture, the
// default) and the lists "Cites" and "Cited by" in words (List). A list with
// nothing in it is left out, and an item with no link at all has no such
// section: "Cited by (0)" said nothing worth a line. Header and Measures
// come from DetailsSheet so the panel opens like every other tool's; the
// links section is drawn the same way (MapPanelSection).
internal static class MapDetails
{
    // enlarge opens the large graph from the button next to the graph's
    // title; null while the large graph is open, where the button would
    // enlarge what is already large.
    public static UIElement For(MapInventory map, MapItem item, Action? enlarge)
    {
        var root = new StackPanel();
        root.Children.Add(Sheet(item).Element);

        MapNeighbourhood around = MapNeighbourhood.Around(map, item);
        if (around.Total == 0) return root;

        var picture = new MapLinkGraph(around);
        var list = new StackPanel { Spacing = 12 };
        AddLinkList(list, "Map_Cites_Format", map.LinksFrom(item).Select(l => (map.Find(l.ToId)!, map.IsMutual(l))));
        AddLinkList(list, "Map_CitedBy_Format", map.LinksTo(item).Select(l => (map.Find(l.FromId)!, map.IsMutual(l))));

        void Show()
        {
            picture.Visibility = _linksAsList ? Visibility.Collapsed : Visibility.Visible;
            list.Visibility = _linksAsList ? Visibility.Visible : Visibility.Collapsed;
        }
        Show();

        // The toggle at the top of Links; the choice lasts while the window is
        // open (the process), through every item the panel shows.
        var pictureItem = new SelectorBarItem { Text = FoldersText.Get("Map_Links_Picture") };
        var listItem = new SelectorBarItem { Text = FoldersText.Get("Map_Links_List") };
        var toggle = new SelectorBar { Margin = new Thickness(-12, 0, 0, 0) };
        toggle.Items.Add(pictureItem);
        toggle.Items.Add(listItem);
        toggle.SelectedItem = _linksAsList ? listItem : pictureItem;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, FoldersText.Get("Map_Links_Toggle_Name"));
        toggle.SelectionChanged += (sender, _) =>
        {
            _linksAsList = ReferenceEquals(sender.SelectedItem, listItem);
            Show();
        };

        var links = new StackPanel { Spacing = 12 };
        links.Children.Add(toggle);
        links.Children.Add(picture);
        links.Children.Add(list);
        root.Children.Add(MapPanelSection.Create(FoldersText.Get("Map_Links_Section"), links, EnlargeButton(enlarge)));
        return root;
    }

    // The form of the links last chosen; Picture until the person chooses.
    private static bool _linksAsList;

    // Three sections apart, in this order: the header the file gives of
    // itself (only when it has one; a server's is the command that starts
    // it), what is measured of it, then, in For, its links.
    private static DetailsSheet Sheet(MapItem item)
    {
        string? tokens = item.EstimatedTokens is int t ? FoldersText.Format("Map_Tokens_Format", MapKindText.Count(t)) : null;

        // A skill or a subagent puts only its name and description in the
        // context at start; said apart, since the box keeps only what loads whole.
        string? startup = !item.IsAlwaysRead && item.EstimatedStartupTokens is int s
            ? FoldersText.Format("Map_Startup_Format", MapKindText.Count(s))
            : null;
        string? location = item.DeclaredAtLine is int line
            ? FoldersText.Format("Map_Location_Line_Format", item.RelativePath, line)
            : null;
        bool server = item.Kind == MapItemKind.McpServer;
        string? declaredName = item.Header?.Name is { } n && n != item.Name ? n : null;

        var sheet = new DetailsSheet($"{MapKindText.Name(item.Kind)} · {MapKindText.Place(item)}", item.Name);
        if (declaredName is not null || item.Summary is not null || item.Header?.Version is not null)
            sheet.Section(
                FoldersText.Get("Map_Header_Section"),
                (FoldersText.Get("Map_Header_Name"), declaredName),
                (FoldersText.Get(server ? "Map_Details_Command" : "Map_Details_Description"), item.Summary),
                (FoldersText.Get("Map_Header_Version"), item.Header?.Version));
        return sheet.Section(
            FoldersText.Get("Map_Measures_Section"),
            (FoldersText.Get("Map_Details_Lines"), item.Lines is int count ? MapKindText.Count(count) : null),
            (FoldersText.Get("Map_Details_Tokens"), tokens),
            (FoldersText.Get("Map_Details_Modified"), EntryFormat.Date(item.Modified, FoldersText.Culture)),
            (FoldersText.Get("Map_Details_Loading"), MapKindText.Loading(item.Loading)),
            (FoldersText.Get("Map_Details_ReadBy"), MapKindText.Readers(item.ReadAtStartBy)),
            (FoldersText.Get("Map_Details_Startup"), startup),
            (FoldersText.Get("Map_Details_Location"), location));
    }

    // "Cites (4)" then one line per item, by name; a link both ways says so
    // after the name, in secondary text (12.8a). Plain text (Open 23). Added
    // to the section only when it holds at least one item.
    private static void AddLinkList(Panel section, string titleKey, IEnumerable<(MapItem Item, bool Mutual)> links)
    {
        List<(MapItem Item, bool Mutual)> ordered = [.. links
            .OrderBy(l => l.Item.Name, FolderNameOrder.Comparer)
            .ThenBy(l => l.Item.RelativePath, StringComparer.Ordinal)];
        if (ordered.Count == 0) return;

        var list = new StackPanel { Spacing = 4 };
        list.Children.Add(new TextBlock
        {
            Text = FoldersText.Format(titleKey, ordered.Count),
            Style = Resource<Style>("CaptionTextBlockStyle"),
            FontWeight = FontWeights.SemiBold,
        });
        foreach ((MapItem item, bool mutual) in ordered)
        {
            var line = new TextBlock
            {
                Style = Resource<Style>("CaptionTextBlockStyle"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
            };
            line.Inlines.Add(new Run { Text = item.Name });
            if (mutual)
                line.Inlines.Add(new Run
                {
                    Text = " · " + FoldersText.Get("Map_Mutual"),
                    Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
                });
            ToolTipService.SetToolTip(line, MapKindText.Place(item));
            list.Children.Add(line);
        }
        section.Children.Add(list);
    }

    // A glyph alone, named by its tooltip and for a screen reader, in the
    // subtle style of the window's other glyph buttons. Its negative margin
    // keeps the title's line as tall as the title, so the graph starts where
    // the other sections' contents do.
    private static Button? EnlargeButton(Action? enlarge)
    {
        if (enlarge is null) return null;
        var button = new Button
        {
            Width = 32,
            Height = 32,
            Padding = new Thickness(0),
            Margin = new Thickness(0, -6, -8, -6),
            Style = Resource<Style>("SubtleButtonStyle"),
            Content = new FontIcon { Glyph = FoldersGlyphs.EnlargeGraph, FontSize = 14 },
        };
        string label = FoldersText.Get("Map_Graph_Enlarge");
        ToolTipService.SetToolTip(button, label);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        button.Click += (_, _) => enlarge();
        return button;
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
