using Deckle.Core;

namespace Deckle.Movies.Views;

// What the self-check drives to photograph the window in each of its states.
// Each step takes the same path a click takes; the listing a step starts is
// awaited by WaitForListingForReviewAsync, so the image shows the state settled.
public sealed partial class MoviesWindow
{
    private FilmListPage? ShownListPage => PageFrame.Content as FilmListPage;

    internal bool HasFilmFolders => Store.Folders.Count > 0;

    // As the picker's answer is taken, once it returns.
    internal Task AddFolderForReviewAsync(string path)
    {
        AddAndOpen(path);
        return Task.CompletedTask;
    }

    // As a click on All films in the pane.
    internal Task ShowAllFilmsForReviewAsync()
    {
        ShowAllFilms(fromPane: true);
        return Task.CompletedTask;
    }

    // As a click on the folder's item in the pane.
    internal Task ShowFolderForReviewAsync(string path)
    {
        FilmFolder folder = Store.Find(path) ?? throw new InvalidOperationException("That folder is not among the added ones.");
        ShowFolder(folder, fromPane: true);
        return Task.CompletedTask;
    }

    // Through the method the menu entry calls.
    internal Task RemoveFolderForReviewAsync(string path)
    {
        RemoveFolder(FolderPaths.Normalize(path));
        return Task.CompletedTask;
    }

    internal void SetPaneOpenForReview(bool open) => _pane.SetOpen(open);

    // Completes when the page shown has finished listing.
    internal Task WaitForListingForReviewAsync() => ShownListPage?.ListedForReview ?? Task.CompletedTask;

    internal int ShownFilmCountForReview => ShownListPage?.ShownFilmCount ?? 0;

    internal IReadOnlyList<string> ShownFilmNamesForReview => ShownListPage?.ShownFilmNames ?? [];

    internal string? ShownHeadingForReview => ShownListPage?.ShownHeading;

    internal bool IsUnreachableNoticeShownForReview => ShownListPage?.IsUnreachableNoticeShown ?? false;

    internal bool CanGoBackForReview => PageFrame.CanGoBack;

    internal Task GoBackForReviewAsync()
    {
        GoBack();
        return Task.CompletedTask;
    }

    internal bool IsSheetShownForReview => PageFrame.Content is FilmSheetPage;

    internal string? SheetHeadingForReview => (PageFrame.Content as FilmSheetPage)?.ShownHeading;

    internal bool IsSheetFailureShownForReview => (PageFrame.Content as FilmSheetPage)?.IsFailureShown ?? false;

    internal IReadOnlyList<(string Section, string Label, string Value, bool FormatDefault)> SheetRowsForReview =>
        (PageFrame.Content as FilmSheetPage)?.ShownRows ?? [];

    internal bool IsListShownForReview => PageFrame.Content is FilmListPage;

    // As a click on the row.
    internal Task OpenFilmForReviewAsync(string displayName)
    {
        (ShownListPage ?? throw new InvalidOperationException("No film list is shown.")).InvokeForReview(displayName);
        return Task.CompletedTask;
    }
}
