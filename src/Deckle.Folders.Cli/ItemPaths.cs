using Deckle.Core;

namespace Deckle.Folders.Cli;

// The path an agent named, checked to be what the command needs.
internal static class ItemPaths
{
    // A file or a folder that exists; returns the path as the stores key it.
    public static string Existing(string path, out bool isFolder)
    {
        string full = Resolve(path);
        isFolder = Directory.Exists(full);
        if (!isFolder && !File.Exists(full)) throw new CommandFailure("Error.PathNotFound", "Reason.PathNotFound", path);
        return full;
    }

    public static string ExistingFile(string path)
    {
        string full = Existing(path, out bool isFolder);
        if (isFolder) throw new CommandFailure("Error.NotAFile", "Reason.NotAFile", path);
        return full;
    }

    public static string ExistingFolder(string path)
    {
        string full = Resolve(path);
        if (!Directory.Exists(full)) throw new CommandFailure("Error.NotAFolder", "Reason.NotAFolder", path);
        return full;
    }

    private static string Resolve(string path)
    {
        try
        {
            return FolderPaths.Normalize(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new CommandFailure("Error.PathNotFound", "Reason.PathNotFound", path);
        }
    }
}
