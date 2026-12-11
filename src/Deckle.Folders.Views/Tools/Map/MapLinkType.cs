using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal static class MapLinkType
{
    public static string Direction(MapLinkDirection direction) => FoldersText.Get(direction switch
    {
        MapLinkDirection.Out => "Map_LinkType_Cites",
        MapLinkDirection.In => "Map_LinkType_CitedBy",
        _ => "Map_LinkType_Both",
    });

    public static string? Kinds(MapInventory map, MapItem centre, MapItem other)
    {
        IEnumerable<MapLink> between = map.LinksFrom(centre).Where(l => Same(l.ToId, other.Id))
            .Concat(map.LinksTo(centre).Where(l => Same(l.FromId, other.Id)));
        MapLinkForm[] forms = [.. between.SelectMany(l => l.Evidence).Select(e => e.Form).Distinct().OrderBy(f => f)];
        return forms.Length == 0 ? null : string.Join(", ", forms.Select(Word));
    }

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
