using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// What is read of one file, off the UI thread, for its panel: the header Map
// reads, a song's tags, and what the file cites when Map would read links
// from it. Nothing here scans the folder.
internal sealed record FileReading(MapHeader? Header, SongTags? Song, bool ListsLinks, IReadOnlyList<MapCitation> Cites)
{
    // A folder: nothing to read from it.
    public static FileReading None { get; } = new(null, null, false, []);

    public static async Task<FileReading> ReadAsync(string path, string folder, CancellationToken cancellation)
    {
        MapHeader? header = MapFileReader.ReadHeader(path);
        SongTags? song = null;
        if (SongFormats.IsSong(path))
        {
            SongTags tags = await SongReader.ReadAsync(path, cancellation);
            song = tags.IsEmpty ? null : tags;
        }
        bool lists = MapFileReader.ListsLinks(path, folder);
        return new FileReading(header, song, lists, lists ? MapFileReader.ReadCites(path, folder) : []);
    }
}
