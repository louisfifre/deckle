namespace Deckle.Folders;

// Where the tags of a song come from: the seam SongReader reads through, so
// its rules are tested without an audio file. The shipped source asks Windows.
public interface ISongTagSource
{
    // Throws when the file cannot be read.
    Task<SongTags> ReadAsync(string path, CancellationToken cancellation);
}
