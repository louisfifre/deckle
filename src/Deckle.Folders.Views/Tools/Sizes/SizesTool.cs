namespace Deckle.Folders.Views;

internal sealed class SizesTool(string moduleDirectory, FileMarkQueue marks, PhotoDescriptions? descriptions) : IFoldersTool
{
    public string Id => "sizes";
    public string Name => FoldersText.Get("Tool_Sizes");
    public string Glyph => FoldersGlyphs.SizesTool;

    public IFoldersToolView CreateView(IFoldersToolHost host) => new SizesView(host, moduleDirectory, marks, descriptions);
}
