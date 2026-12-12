using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// The type of a link in words (dictation D58): which way it goes (it cites,
// it is cited by, or both ways) and, when the model holds one, the kind of
// link, read from where the link was found: a Markdown link, an import (@path)
// or a mention. The picture says it on a line's tooltip and the list beside
// each link, with the same text.
internal static class MapLinkType
{
    // "Cites", "Cited by" or "Both ways".
    public static string Direction(MapLinkDirection direction) => FoldersText.Get(direction switch
    {
        MapLinkDirection.Out => "Map_LinkType_Cites",
        MapLinkDirection.In => "Map_LinkType_CitedBy",
        _ => "Map_LinkType_Both",
    });

    // The kinds of the links between two items, in the enum's order, each
    // once; null when the model records none.
    public static string? Kinds(MapInventory map, MapItem centre, MapItem other)
    {
        IEnumerable<MapLink> between = map.LinksFrom(centre).Where(l => Same(l.ToId, other.Id))
            .Concat(map.LinksTo(centre).Where(l => Same(l.FromId, other.Id)));
        MapLinkForm[] forms = [.. between.SelectMany(l => l.Evidence).Select(e => e.Form).Distinct().OrderBy(f => f)];
        return forms.Length == 0 ? null : string.Join(", ", forms.Select(Word));
    }

    // "Cites · import": the direction, then the kind when there is one.
    public static string Text(MapLinkDirection direction, string? kinds) =>
        kinds is null ? Direction(direction) : FoldersText.Format("Map_LinkType_Format", Direction(direction), kinds);

    private static string Word(MapLinkForm form) => FoldersText.Get(form switch
    {
        MapLinkForm.Import => "Map_LinkKind_Import",
        MapLinkForm.Mention => "Map_LinkKind_Mention",
        _ => "Map_LinkKind_Link",
    });

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
