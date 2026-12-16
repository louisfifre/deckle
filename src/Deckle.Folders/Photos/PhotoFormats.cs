namespace Deckle.Folders;

public static class PhotoFormats
{
    private static readonly HashSet<string> RawExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".3fr", ".ari", ".arw", ".bay", ".bmq", ".cap", ".cine", ".cr2", ".cr3", ".crw",
        ".cs1", ".dc2", ".dcr", ".dng", ".erf", ".fff", ".gpr", ".ia", ".iiq", ".k25",
        ".kc2", ".kdc", ".mdc", ".mef", ".mos", ".mrw", ".nef", ".nrw", ".orf", ".ori",
        ".pef", ".pxn", ".qtk", ".raf", ".raw", ".rdc", ".rw2", ".rwl", ".sr2", ".srf",
        ".srw", ".sti", ".x3f",
    };

    private static readonly HashSet<string> DevelopedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".jfif", ".tif", ".tiff", ".heic", ".heif", ".hif", ".avif", ".webp", ".jxl",
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".mkv", ".avi", ".webm", ".m4v", ".3gp", ".3g2",
    };

    public static IReadOnlyCollection<string> Raw => RawExtensions;

    public static IReadOnlyCollection<string> Developed => DevelopedExtensions;

    public static bool IsPhoto(string path)
    {
        string ext = Path.GetExtension(path);
        return RawExtensions.Contains(ext) || DevelopedExtensions.Contains(ext);
    }

    public static IReadOnlyCollection<string> Videos => VideoExtensions;

    public static bool IsVideo(string path) => VideoExtensions.Contains(Path.GetExtension(path));

    public static bool IsMedia(string path) => IsPhoto(path) || IsVideo(path);

    public static bool IsRaw(string path) => RawExtensions.Contains(Path.GetExtension(path));
}
