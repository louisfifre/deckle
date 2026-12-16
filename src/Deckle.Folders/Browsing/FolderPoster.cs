namespace Deckle.Folders;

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
