using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// What the details panel holds for an item of the map (board 12.8a; spec,
// Picturing what a folder holds, 6 and 7): what it is and where, then three
// sections apart: its Header (only when the file has one), its Measures, and
// then the group of its properties (when it has a value, or in Edit), and last its Links, with a toggle between the small graph (Picture, the
// default) and the lists "Cites" and "Cited by" in words (List). A list with
// nothing in it is left out, and an item with no link at all has no such
// section: "Cited by (0)" said nothing worth a line. Header and Measures
// come from DetailsSheet so the panel opens like every other tool's; the
// links section is drawn the same way (MapPanelSection).
internal static class MapDetails
{
    public static UIElement For(MapInventory map, MapItem item, Func<MapItem, MenuFlyout?>? menuOf = null,
        Action<MapLinkGraph>? graphBuilt = null)
    {
        var root = new StackPanel();
        DetailsSheet sheet = Sheet(item);
        root.Children.Add(sheet.Element);

        // A file's properties group and Edit are the ones of every Details
        // pane (PropertiesEditor), after the measures and the header and
        // before the groups of the type (Links). A server is a few lines of a
        // shared file, not a file of its own: it has none.
        if (item.Kind != MapItemKind.McpServer)
        {
            var editor = new PropertiesEditor(FoldersToolCatalog.ItemProperties, FoldersToolCatalog.MarkQueue, [item.Path]);
            editor.Attach(sheet);
            editor.PlaceSection(sheet);
            root.Tag = editor;
            _ = editor.LoadAsync();
        }

        MapNeighbourhood around = MapNeighbourhood.Around(map, item);
        if (around.Total == 0) return root;

        var picture = new MapLinkGraph(around, menuOf, other => MapLinkType.Kinds(map, item, other));
        graphBuilt?.Invoke(picture);
        var list = new StackPanel { Spacing = 12 };
        AddLinkList(list, "Map_Cites_Format", map.LinksFrom(item).Select(l => (map.Find(l.ToId)!, map.IsMutual(l))), map, item, MapLinkDirection.Out);
        AddLinkList(list, "Map_CitedBy_Format", map.LinksTo(item).Select(l => (map.Find(l.FromId)!, map.IsMutual(l))), map, item, MapLinkDirection.In);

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
        root.Children.Add(MapPanelSection.Create(FoldersText.Get("Map_Links_Section"), links));
        return root;
    }

    // The titles of the sections of a panel built by For, top to bottom, for
    // the self-check: the sheet's sections after its head, then Links.
    internal static IReadOnlyList<string> SectionTitles(UIElement? panel)
    {
        var titles = new List<string>();
        if (panel is not StackPanel root) return titles;
        foreach (UIElement child in root.Children)
        {
            // The sheet: its first child is the head (kind and name), not a section.
            IEnumerable<UIElement> sections = child is StackPanel sheet && ReferenceEquals(child, root.Children[0])
                ? sheet.Children.Skip(1)
                : [child];
            foreach (UIElement section in sections)
                if (section is StackPanel { Children: [TextBlock title, ..], Visibility: Visibility.Visible }) titles.Add(title.Text);
        }
        return titles;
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
            (FoldersText.Get("Details_Size"), item.Size is long bytes ? EntryFormat.Size(bytes, FoldersText.Culture) : null, (string?)null),
            (FoldersText.Get("Map_Details_Lines"), item.Lines is int count ? MapKindText.Count(count) : null, null),
            (FoldersText.Get("Map_Details_Tokens"), tokens, null),
            (FoldersText.Get("Map_Details_Modified"), EntryFormat.Date(item.Modified, FoldersText.Culture), null),
            (FoldersText.Get("Map_Details_Loading"), MapKindText.Loading(item.Loading), MapKindText.LoadingTip(item.Loading)),
            (FoldersText.Get("Map_Details_ReadBy"), MapKindText.Readers(item.ReadAtStartBy), null),
            (FoldersText.Get("Map_Details_Startup"), startup, null),
            (FoldersText.Get("Map_Details_Location"), location, null));
    }

    // Plain text (Open 23), the list every panel draws (LinkList).
    // Each link says its type beside its name, the same words as the picture's
    // line (MapLinkType): its way (both ways when the other cites back), then
    // its kind.
    private static void AddLinkList(Panel section, string titleKey, IEnumerable<(MapItem Item, bool Mutual)> links,
        MapInventory map, MapItem item, MapLinkDirection way) =>
        LinkList.Add(section, titleKey, links.Select(l => new LinkLine(l.Item.Name, MapKindText.Place(l.Item), l.Mutual,
            MapLinkType.Text(l.Mutual ? MapLinkDirection.Both : way, MapLinkType.Kinds(map, item, l.Item)))));
}
