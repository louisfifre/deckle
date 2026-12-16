using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal sealed record FileReading(MapHeader? Header, SongTags? Song, bool ListsLinks, IReadOnlyList<MapCitation> Cites)
{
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
