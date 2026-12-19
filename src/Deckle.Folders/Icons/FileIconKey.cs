namespace Deckle.Folders;

public readonly record struct FileIconKey(string Subject, bool PerFile, int PixelSize)
{
    private static readonly HashSet<string> PerFileExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".lnk", ".url", ".ico", ".cur", ".ani", ".msi",
    };

    public static FileIconKey For(string path, bool isFolder, int pixelSize)
    {
        if (isFolder) return new FileIconKey(path.ToLowerInvariant(), PerFile: true, pixelSize);
        string extension = Path.GetExtension(path);
        return PerFileExtensions.Contains(extension)
            ? new FileIconKey(path.ToLowerInvariant(), PerFile: true, pixelSize)
            : new FileIconKey(extension.ToLowerInvariant(), PerFile: false, pixelSize);
    }
}

public readonly record struct FileThumbnailKey(string Path, int PixelSize, long LastWriteUtcTicks)
{
    public static FileThumbnailKey For(string path, int pixelSize, DateTime lastWriteUtc) =>
        new(path.ToLowerInvariant(), pixelSize, lastWriteUtc.Ticks);
}
