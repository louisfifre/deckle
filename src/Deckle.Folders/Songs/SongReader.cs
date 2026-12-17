using Deckle.Diagnostics;

namespace Deckle.Folders;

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
            DeckleFoldersSource.Log.SongReadFailed(Path.GetExtension(path).ToLowerInvariant(), ExceptionTypeName.Of(ex));
            return SongTags.None;
        }
    }
}
