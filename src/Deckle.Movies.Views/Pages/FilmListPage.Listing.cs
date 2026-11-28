using Microsoft.UI.Xaml;

namespace Deckle.Movies.Views;

// The listing of the page and what it draws of the answer.
public sealed partial class FilmListPage
{
    private async Task ListAsync()
    {
        _listing?.Cancel();
        var source = _listing = new CancellationTokenSource();
        CancellationToken ct = source.Token;

        // A copy: the store's list changes on the UI thread, the listing reads it off it.
        FilmFolder[] folders = _request.Folder is { } one ? [one] : [.. _request.Store.Folders];
        ShowListing();

        FilmShelf shelf;
        if (folders.Length == 0) shelf = new FilmShelf([], []);
        else
        {
            try
            {
                shelf = _request.Folder is { } folder
                    ? await _request.Library.ListFolderAsync(folder, ct)
                    : await _request.Library.ListAllAsync(folders, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                // Logged by type only: a message may carry a path.
                DeckleMoviesSource.Log.FilmListingFailed(_request.Folder is null ? "all" : "folder", ex.GetType().Name);
                if (!ct.IsCancellationRequested) ShowListingFailed();
                return;
            }
        }

        // A listing superseded while it ended draws nothing.
        if (ct.IsCancellationRequested) return;
        ShowShelf(shelf, folders.Length);
    }

    // The heading stays; the ring says the films are being looked for. On a
    // folder's page the path is already known.
    private void ShowListing()
    {
        // Films already drawn stay while the listing runs again (Back from a
        // sheet, F5), so the list keeps its place; the ring shows only when
        // there is nothing to look at.
        bool keepRows = _rows.Count > 0;
        if (!keepRows) FilmList.Visibility = Visibility.Collapsed;
        NoFolderState.Visibility = Visibility.Collapsed;
        NoFilmText.Visibility = Visibility.Collapsed;
        UnreachableBar.IsOpen = false;
        ListingFailedBar.IsOpen = false;
        ListingRing.Visibility = keepRows ? Visibility.Collapsed : Visibility.Visible;
        ListingRing.IsActive = !keepRows;
        SetSummary(_request.Folder?.Path);
    }

    private void ShowShelf(FilmShelf shelf, int folderCount)
    {
        // The same films as drawn: the list is left alone, so it keeps its scroll.
        if (!shelf.Films.SequenceEqual(_rows.Select(r => r.Film)))
        {
            _rows = [.. shelf.Films.Select(FilmRow.From)];
            FilmList.ItemsSource = _rows;
        }
        ListingRing.IsActive = false;
        ListingRing.Visibility = Visibility.Collapsed;

        // The message of an empty list says "none found" only of folders that
        // could be looked into.
        int reachable = folderCount - shelf.Unreachable.Count;
        FilmList.Visibility = _rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoFolderState.Visibility = folderCount == 0 ? Visibility.Visible : Visibility.Collapsed;
        bool noFilm = _rows.Count == 0 && reachable > 0;
        NoFilmText.Visibility = noFilm ? Visibility.Visible : Visibility.Collapsed;
        if (noFilm) NoFilmText.Text = MoviesText.Get(_request.Folder is null ? "Empty_Folders" : "Empty_Folder");

        ShowUnreachable(shelf.Unreachable.Count);
        string count = _rows.Count switch
        {
            0 => MoviesText.Get("Films_Count_None"),
            1 => MoviesText.Get("Films_Count_One"),
            _ => MoviesText.Format("Films_Count_Many_Format", _rows.Count),
        };
        // With no folder added the empty state speaks alone: a count line
        // would repeat it.
        SetSummary(folderCount == 0 ? null
            : _request.Folder is { } folder ? MoviesText.Format("Films_CountAndPath_Format", count, folder.Path) : count);
    }

    // The listing threw: the ring stops, the list is emptied so nothing stale
    // shows, and the bar says what to do.
    private void ShowListingFailed()
    {
        _rows = [];
        FilmList.ItemsSource = _rows;
        ListingRing.IsActive = false;
        ListingRing.Visibility = Visibility.Collapsed;
        ListingFailedBar.IsOpen = true;
        SetSummary(_request.Folder?.Path);
    }

    private void ShowUnreachable(int unreachable)
    {
        if (unreachable == 0)
        {
            UnreachableBar.IsOpen = false;
            return;
        }
        UnreachableBar.Title = _request.Folder is not null ? MoviesText.Get("Unreachable_Folder_Title")
            : unreachable == 1 ? MoviesText.Get("Unreachable_Folders_One_Title")
            : MoviesText.Format("Unreachable_Folders_Many_Title_Format", unreachable);
        UnreachableBar.Message = MoviesText.Get("Unreachable_Message");
        UnreachableBar.IsOpen = true;
    }

    private void SetSummary(string? text)
    {
        SummaryText.Text = text ?? "";
        SummaryText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }
}
