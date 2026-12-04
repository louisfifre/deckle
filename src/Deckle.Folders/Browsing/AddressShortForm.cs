using Deckle.Core;

namespace Deckle.Folders;

// The drive and the current folder's name the address field shows (boards
// 24/11, C1, B1): the drive before the segments of the full form, which every
// width shows (the bar folds the first segments as the width runs out). Pure,
// so the rule is tested without a window. The ellipsis that stood for the folders in between is gone: the
// field shows the whole path whenever it fits (Louis, 2026-12-02).
//
// DriveLabel is the root of the added folder's path without its trailing
// separator ("D:", "\server\share"). It is null when the added folder is that
// root itself, because its own name already reads "D:" and the field would say
// "D: > D:".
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
