namespace Deckle.Folders;

public static class FileContentPresence
{
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes NotLocal = FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess;

    public static bool IsLocal(FileAttributes attributes) => (attributes & NotLocal) == 0;
}
