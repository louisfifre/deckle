using Microsoft.UI.Xaml;

namespace Deckle.Movies.Views;

public sealed partial class FilmListPage
{
    internal Task ListedForReview => _listed;

    internal int ShownFilmCount => _rows.Count;

    internal IReadOnlyList<string> ShownFilmNames => [.. _rows.Select(r => r.Name)];

    internal string ShownHeading => HeadingText.Text;

    internal bool IsUnreachableNoticeShown => UnreachableBar.IsOpen;

    internal bool IsListingFailedNoticeShown => ListingFailedBar.IsOpen;

    internal IReadOnlyList<string> ShownFilmDetails => [.. _rows.Select(r => r.Detail)];

    internal string UnreachableTitle => UnreachableBar.Title;

    internal bool IsEmptyAddButtonShown =>
        NoFolderState.Visibility == Visibility.Visible && EmptyAddButton.IsLoaded && EmptyAddButton.ActualWidth > 0;

    internal bool IsCountLineShown => SummaryText.Visibility == Visibility.Visible;

    internal void InvokeForReview(string displayName)
    {
        FilmRow row = _rows.FirstOrDefault(r => r.Name == displayName)
            ?? throw new InvalidOperationException($"The page shows no film named \"{displayName}\".");
        Open(row);
    }
}
