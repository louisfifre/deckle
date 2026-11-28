using Deckle.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Movies.Views;

// The places of the window and Back. A place is All films, one added folder,
// or a film's sheet; the Frame's back stack is the history, so Back is the
// Frame's, and the pane follows whichever page the Frame shows.
public sealed partial class MoviesWindow
{
    // The list page the Frame shows, or null when it shows another page.
    private FilmListRequest? CurrentList => (PageFrame.Content as FilmListPage)?.Request;

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<FilmListPage, object> _heardPages = new();

    private void ShowAllFilms(bool fromPane) =>
        Show(new FilmListRequest(MoviesText.Get("Nav_AllFilms"), null, Store, Library), fromPane);

    private void ShowFolder(FilmFolder folder, bool fromPane) =>
        Show(new FilmListRequest(folder.Name, folder, Store, Library), fromPane);

    // A page chosen in the pane takes the place of the one shown, so it does
    // not slide in (a Windows Settings page does the same); one reached any
    // other way slides in as the Frame's default does.
    private void Show(FilmListRequest request, bool fromPane)
    {
        // Choosing the place already shown stacks nothing on the history.
        if (CurrentList is { } shown && SamePlace(shown, request)) return;

        if (fromPane) PageFrame.Navigate(typeof(FilmListPage), request, new SuppressNavigationTransitionInfo());
        else PageFrame.Navigate(typeof(FilmListPage), request);
    }

    private static bool SamePlace(FilmListRequest a, FilmListRequest b) =>
        a.Folder is null
            ? b.Folder is null
            : b.Folder is not null && FolderPaths.Comparer.Equals(a.Folder.Path, b.Folder.Path);

    // After every navigation, Back or forward: the pane marks the item of the
    // page shown, Back is enabled when there is somewhere to go back to, and
    // the page's own events are heard.
    private void OnPageNavigated(object sender, NavigationEventArgs e)
    {
        AppTitleBar.IsBackButtonEnabled = PageFrame.CanGoBack;

        // A cached list page comes back as the same instance: it is heard once.
        if (e.Content is FilmListPage page && _heardPages.TryAdd(page, null!))
        {
            page.FilmInvoked += OpenFilm;
            page.AddFolderRequested += () => _ = PickAndAddFolderAsync();
        }

        // A film's sheet leaves the pane as it is: the item of the list it
        // came from stays selected.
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

    // A folder that is no longer added loses its pages from the history.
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

    // The sheet slides in as the Frame's default does, and Back returns to the list.
    private void OpenFilm(FilmEntry film) => PageFrame.Navigate(typeof(FilmSheetPage), film);
}
