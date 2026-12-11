namespace Deckle.Folders.Views;

internal sealed class MapTool(string moduleDirectory, FileMarkQueue marks) : IFoldersTool
{
    public string Id => "map";
    public string Name => FoldersText.Get("Tool_Map");
    public string Glyph => FoldersGlyphs.MapTool;

    public IFoldersToolView CreateView(IFoldersToolHost host) => new MapView(host, new ShellFileLauncher(), new ShellRecycleBin(), moduleDirectory, marks);
}
