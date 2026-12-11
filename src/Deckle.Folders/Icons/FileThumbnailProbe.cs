namespace Deckle.Folders;

public sealed record FileThumbnailProbe(DateTime LastWriteUtc, bool IsLocal)
{
    public static FileThumbnailProbe? Read(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists) return null;
            return new FileThumbnailProbe(file.LastWriteTimeUtc, FileContentPresence.IsLocal(file.Attributes));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
