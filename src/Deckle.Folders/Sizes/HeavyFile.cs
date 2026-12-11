namespace Deckle.Folders;

public sealed record HeavyFile(string Name, string Path, long Size)
{
    public string FolderRelativeTo(string place)
    {
        string folder = System.IO.Path.GetDirectoryName(Path) ?? "";
        string relative = System.IO.Path.GetRelativePath(place, folder);
        return relative == "." ? "" : relative;
    }
}
