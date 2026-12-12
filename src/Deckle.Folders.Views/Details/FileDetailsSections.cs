using Microsoft.UI.Xaml.Controls;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// The sections that join a file's panel after its size, date and place, each
// added only when it has something to say: the header, the groups, Links.
// MapDetails draws the same header and the same lists for Map's own panel.
internal static class FileDetailsSections
{
    // The header the file declares of itself; nothing when it declares none.
    public static void AddHeader(DetailsSheet sheet, MapHeader? header)
    {
        if (header is null) return;
        sheet.Section(
            FoldersText.Get("Map_Header_Section"),
            (FoldersText.Get("Map_Header_Name"), header.Name),
            (FoldersText.Get("Map_Details_Description"), header.Description),
            (FoldersText.Get("Map_Header_Version"), header.Version));
    }

    // The Song group of an audio file: each line only when the file holds it.
    public static void AddSong(DetailsSheet sheet, SongTags? song, PropertiesEditor editor)
    {
        if (song is null || song.IsEmpty) return;
        sheet.Section(
            FoldersText.Get("Song_Section"),
            (FoldersText.Get("Song_Title"), song.Title),
            (FoldersText.Get("Song_Artist"), song.Artist),
            (FoldersText.Get("Song_Album"), song.Album),
            (FoldersText.Get("Song_Year"), song.Year?.ToString(FoldersText.Culture)),
            (FoldersText.Get("Song_Track"), song.Track?.ToString(FoldersText.Culture)));
        editor.CaptionReadOnly(sheet);
    }

    // Links, last: what the file cites, read from the file itself, and, when
    // the window already holds Map's inventory of the folder, what cites it.
    // Either side shows only when it holds a file; with neither, no section.
    public static void AddLinks(DetailsSheet sheet, string path, IReadOnlyList<MapCitation> cites, MapInventory? map)
    {
        MapItem? item = map?.FindFile(path);
        IEnumerable<LinkLine> cited = cites.Select(c => new LinkLine(c.Name, c.RelativePath, Mutual(map, item, c.RelativePath)));
        IEnumerable<LinkLine> citedBy = item is null || map is null
            ? []
            : map.LinksTo(item).Select(l => map.Find(l.FromId)).OfType<MapItem>()
                .Select(i => new LinkLine(i.Name, MapKindText.Place(i), Mutual(map, item, i.Id)));

        var links = new StackPanel { Spacing = 12 };
        LinkList.Add(links, "Map_Cites_Format", cited);
        LinkList.Add(links, "Map_CitedBy_Format", citedBy);
        if (links.Children.Count > 0) sheet.Section(FoldersText.Get("Map_Links_Section"), links);
    }

    // A link both ways, known only when the inventory holds both files.
    private static bool Mutual(MapInventory? map, MapItem? item, string otherId) =>
        item is not null && map?.Find(otherId) is { } other
        && map.LinksFrom(item).Any(l => Same(l.ToId, other.Id))
        && map.LinksFrom(other).Any(l => Same(l.ToId, item.Id));

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
