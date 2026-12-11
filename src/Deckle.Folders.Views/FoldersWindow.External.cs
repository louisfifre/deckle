using Deckle.Folders;
using Deckle.Core;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    public Task OpenFolderAsync(string path)
    {
        _pane.CloseIfOverPage();
        return AddAndOpen(FolderPaths.Normalize(path));
    }
}
