using Deckle.Core;

namespace Deckle.Folders;

public sealed record AddressShortForm(string? DriveLabel, string CurrentName)
{
    public static AddressShortForm Of(FolderPlace place)
    {
        string root = place.Root.Path;
        string driveRoot = System.IO.Path.GetPathRoot(root) ?? "";
        bool addedFolderIsDrive = FolderPaths.Comparer.Equals(FolderPaths.Normalize(root), FolderPaths.Normalize(driveRoot));
        string? drive = driveRoot.Length == 0 || addedFolderIsDrive
            ? null
            : driveRoot.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
        return new AddressShortForm(drive, place.Name);
    }
}
