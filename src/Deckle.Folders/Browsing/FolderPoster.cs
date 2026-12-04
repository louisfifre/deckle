namespace Deckle.Folders;

// The poster of a folder: the image that stands for it (movies glossary,
// "Poster"), the file folder.jpg the person puts in it, as File Explorer
// takes it. The glossary names the one file, so no other name stands in:
// poster.png, cover.jpg and the like are ordinary files here.
//
// Found by one listing of the folder, never recursive; the name is matched
// without regard to case. It touches the disk, so callers run it off the UI
// thread.
public static class FolderPoster
{
    public const string FileName = "folder.jpg";

    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        MatchCasing = MatchCasing.CaseInsensitive,
        AttributesToSkip = FileAttributes.Directory,
    };

    // The full path of the poster, or null when the folder holds none or
    // cannot be read.
    public static string? Find(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder, FileName, Options).FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
