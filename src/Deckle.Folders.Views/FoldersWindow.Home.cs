namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    private HomeView? _home;

    private HomeView Home
    {
        get
        {
            if (_home is null)
            {
                _home = new HomeView();
                _home.FolderOpened += OpenHomeTile;
            }
            return _home;
        }
    }

    private void OpenHomeTile(AddedFolder folder)
    {
        if (_folders.Find(folder.Path) is null) return;
        _ = NavigateTo(FolderPlace.AtRoot(folder));
    }
}
