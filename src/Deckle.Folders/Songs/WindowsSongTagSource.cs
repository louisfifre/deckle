using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Deckle.Folders;

public sealed class WindowsSongTagSource : ISongTagSource
{
    public async Task<SongTags> ReadAsync(string path, CancellationToken cancellation)
    {
        StorageFile file = await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation);
        MusicProperties music = await file.Properties.GetMusicPropertiesAsync().AsTask(cancellation);
        return SongTags.Of(music.Title, music.Artist, music.Album, music.Year, music.TrackNumber);
    }
}
