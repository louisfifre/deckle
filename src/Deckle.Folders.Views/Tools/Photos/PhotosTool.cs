namespace Deckle.Folders.Views;

internal sealed class PhotosTool(string moduleDirectory, FileMarkQueue marks, PhotoDescriptions? descriptions) : IFoldersTool
{
    public string Id => "photos";
    public string Name => FoldersText.Get("Tool_Media");
    public string Glyph => FoldersGlyphs.PhotosTool;

    public IFoldersToolView CreateView(IFoldersToolHost host) => new PhotosView(host, moduleDirectory, marks, new ShellRecycleBin(), new ShellFileLauncher(), descriptions);
}
