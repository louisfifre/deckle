namespace Deckle.Folders;

// Reads the tags of a song for the Details pane. A file that is not one of
// the song formats has none, and a song that cannot be read shows without its
// group: the failure is logged (extension and error type, never a value).
public static class SongReader
{
    public static async Task<SongTags> ReadAsync(string path, CancellationToken cancellation, ISongTagSource? source = null)
    {
        if (!SongFormats.IsSong(path)) return SongTags.None;
        try
        {
            SongTags tags = await (source ?? new WindowsSongTagSource()).ReadAsync(path, cancellation);
            return tags.Normalised();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.SongReadFailed(Path.GetExtension(path).ToLowerInvariant(), ex.GetType().Name);
            return SongTags.None;
        }
    }
}
