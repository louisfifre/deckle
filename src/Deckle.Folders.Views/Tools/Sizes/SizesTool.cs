namespace Deckle.Folders.Views;

// The sizes tool (spec, Sizes; boards 12.7, 12.21, 12.23): the folder as the
// file tool's list shows it, with what every folder and file weighs and its
// share of the total, and the heaviest files. It hosts the file tool's list,
// so it takes what that one takes: the module's data folder and the marks'
// queue (FoldersToolCatalog).
internal sealed class SizesTool(string moduleDirectory, FileMarkQueue marks, PhotoDescriptions? descriptions) : IFoldersTool
{
    public string Id => "sizes";
    public string Name => FoldersText.Get("Tool_Sizes");
    public string Glyph => FoldersGlyphs.SizesTool;

    public IFoldersToolView CreateView(IFoldersToolHost host) => new SizesView(host, moduleDirectory, marks, descriptions);
}
