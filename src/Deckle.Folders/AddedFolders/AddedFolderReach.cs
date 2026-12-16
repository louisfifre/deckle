namespace Deckle.Folders;

public enum AddedFolderReachability
{
    Reachable,
    NotFound,
    Unreadable,
}

public static class AddedFolderReach
{
    public static AddedFolderReachability Check(string path)
    {
        try
        {
            if (!Directory.Exists(path)) return AddedFolderReachability.NotFound;
            using IEnumerator<string> entries = Directory.EnumerateFileSystemEntries(path).GetEnumerator();
            entries.MoveNext();
            return AddedFolderReachability.Reachable;
        }
        catch (DirectoryNotFoundException) { return AddedFolderReachability.NotFound; }
        catch (UnauthorizedAccessException) { return AddedFolderReachability.Unreadable; }
        catch (IOException) { return AddedFolderReachability.Unreadable; }
    }
}
