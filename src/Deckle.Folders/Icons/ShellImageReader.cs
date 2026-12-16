namespace Deckle.Folders;

public static class ShellImageReader
{
    public static ShellImage? ReadIcon(string path, int pixelSize) =>
        Read(path, pixelSize, ShellImageNativeMethods.SIIGBF_ICONONLY);

    public static ShellImage? ReadCachedThumbnail(string path, int pixelSize) =>
        Read(path, pixelSize, ThumbnailFlags | ShellImageNativeMethods.SIIGBF_INCACHEONLY);

    public static ShellImage? ExtractThumbnail(string path, int pixelSize) =>
        Read(path, pixelSize, ThumbnailFlags);

    private const int ThumbnailFlags =
        ShellImageNativeMethods.SIIGBF_THUMBNAILONLY | ShellImageNativeMethods.SIIGBF_BIGGERSIZEOK;

    private static ShellImage? Read(string path, int pixelSize, int flags)
    {
        if (pixelSize <= 0 || string.IsNullOrEmpty(path)) return null;
        try
        {
            return ShellImageNativeMethods.TryGetImage(path, pixelSize, flags, out ShellImage? image) >= 0 ? image : null;
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.SEHException)
        {
            return null;
        }
    }
}
