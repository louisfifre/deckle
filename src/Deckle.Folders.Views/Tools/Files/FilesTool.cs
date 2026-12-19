namespace Deckle.Folders.Views;

internal sealed class FilesTool(string moduleDirectory, FileMarkQueue marks, PhotoDescriptions? descriptions) : IFoldersTool
{
    public string Id => "files";
    public string Name => FoldersText.Get("Tool_Files");
    public string Glyph => FoldersGlyphs.FilesTool;

    public IFoldersToolView CreateView(IFoldersToolHost host) =>
        new FilesView(host, moduleDirectory, marks, new ShellRecycleBin(), new ShellFileLauncher(), descriptions);
}
