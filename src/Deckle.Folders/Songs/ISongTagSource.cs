namespace Deckle.Folders;

public interface ISongTagSource
{
    Task<SongTags> ReadAsync(string path, CancellationToken cancellation);
}
