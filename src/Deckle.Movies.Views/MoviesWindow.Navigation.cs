using Deckle.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Movies.Views;

public sealed partial class MoviesWindow
{
    private FilmListRequest? CurrentList => (PageFrame.Content as FilmListPage)?.Request;

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<FilmListPage, object> _heardPages = new();

    private void ShowAllFilms(bool fromPane) =>
        Show(new FilmListRequest(MoviesText.Get("Nav_AllFilms"), null, Store, Library), fromPane);

    private void ShowFolder(FilmFolder folder, bool fromPane) =>
        Show(new FilmListRequest(folder.Name, folder, Store, Library), fromPane);

    private void Show(FilmListRequest request, bool fromPane)
    {
        if (CurrentList is { } shown && SamePlace(shown, request)) return;

        if (fromPane) PageFrame.Navigate(typeof(FilmListPage), request, new SuppressNavigationTransitionInfo());
        else PageFrame.Navigate(typeof(FilmListPage), request);
    }

    private static bool SamePlace(FilmListRequest a, FilmListRequest b) =>
        a.Folder is null
            ? b.Folder is null
            : b.Folder is not null && FolderPaths.Comparer.Equals(a.Folder.Path, b.Folder.Path);

    private void OnPageNavigated(object sender, NavigationEventArgs e)
    {
        AppTitleBar.IsBackButtonEnabled = PageFrame.CanGoBack;

        if (e.Content is FilmListPage page && _heardPages.TryAdd(page, null!))
        {
            page.FilmInvoked += OpenFilm;
            page.AddFolderRequested += () => _ = PickAndAddFolderAsync();
        }

        if (e.Parameter is FilmListRequest request) SelectItemOf(request);
    }

    private void SelectItemOf(FilmListRequest request)
    {
        Nav.SelectedItem = request.Folder is null ? AllFilmsItem : FindFolderItem(request.Folder.Path)?.Item;
    }

    private void OnBackRequested(TitleBar sender, object args) => GoBack();

    private void OnBackAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        GoBack();
    }

    private void GoBack()
    {
        if (PageFrame.CanGoBack) PageFrame.GoBack();
    }

    private void ForgetPagesOf(string folderPath)
    {
        for (int i = PageFrame.BackStack.Count - 1; i >= 0; i--)
        {
            if (PageFrame.BackStack[i].Parameter is FilmListRequest { Folder: { } folder }
                && FolderPaths.Comparer.Equals(folder.Path, folderPath))
                PageFrame.BackStack.RemoveAt(i);
        }
        AppTitleBar.IsBackButtonEnabled = PageFrame.CanGoBack;
    }

    private void OpenFilm(FilmEntry film) => PageFrame.Navigate(typeof(FilmSheetPage), film);
}
