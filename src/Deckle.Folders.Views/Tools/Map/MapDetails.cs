using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// What the details panel holds for an item of the map (board 12.8a): what it
// is and where, its details, then its links apart from them (spec, Details
// panel: "For an item that has links, the panel separates its details from
// its links"): one section, "Links", at the end of the panel, with "Cites"
// and "Cited by" in words, then the small graph that draws them (Louis,
// 2026-12-02: the graph is called Links and comes last). A list with nothing
// in it is left out, and an item with no link at all has no such section:
// "Cited by (0)" said nothing worth a line. The details come from
// DetailsSheet so the panel opens like every other tool's; the links section
// is drawn the same way (MapPanelSection).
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

        var links = new StackPanel { Spacing = 12 };
        AddLinkList(links, "Map_Cites_Format", map.LinksFrom(item).Select(l => (map.Find(l.ToId)!, map.IsMutual(l))));
        AddLinkList(links, "Map_CitedBy_Format", map.LinksTo(item).Select(l => (map.Find(l.FromId)!, map.IsMutual(l))));
        links.Children.Add(new MapLinkGraph(around));
        root.Children.Add(MapPanelSection.Create(FoldersText.Get("Map_Links_Section"), links, EnlargeButton(enlarge)));
        return root;
    }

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
        string summaryLabel = FoldersText.Get(item.Kind == MapItemKind.McpServer ? "Map_Details_Command" : "Map_Details_Description");

        return new DetailsSheet($"{MapKindText.Name(item.Kind)} · {MapKindText.Place(item)}", item.Name)
            .Section(
                FoldersText.Get("Map_Details_Section"),
                (summaryLabel, item.Summary),
                (FoldersText.Get("Map_Details_Loading"), MapKindText.Loading(item.Loading)),
                (FoldersText.Get("Map_Details_ReadBy"), MapKindText.Readers(item.ReadAtStartBy)),
                (FoldersText.Get("Map_Details_Startup"), startup),
                (FoldersText.Get("Map_Details_Lines"), item.Lines is int n ? MapKindText.Count(n) : null),
                (FoldersText.Get("Map_Details_Tokens"), tokens),
                (FoldersText.Get("Map_Details_Modified"), EntryFormat.Date(item.Modified, FoldersText.Culture)),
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
