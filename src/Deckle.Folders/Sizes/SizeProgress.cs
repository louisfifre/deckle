namespace Deckle.Folders;

public enum SizeScanState
{
    Running,
    Completed,
    Cancelled,
    Failed,
}

public readonly record struct SizeProgress(
    SizeScanState State,
    long FoldersSeen,
    long FilesSeen,
    long BytesSummed,
    long UnreadableFolders,
    long LinksSkipped,
    long ChildFoldersMeasured,
    long ChildFolders,
    TimeSpan Elapsed);
