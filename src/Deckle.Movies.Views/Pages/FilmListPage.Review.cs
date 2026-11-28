using Microsoft.UI.Xaml;

namespace Deckle.Movies.Views;

// What the window's review surface reads of the page. Plain reads of what the
// page drew: nothing here draws.
public sealed partial class FilmListPage
{
    // Completes when the listing the page last started has ended, drawn or
    // superseded.
    internal Task ListedForReview => _listed;

    internal int ShownFilmCount => _rows.Count;

    internal IReadOnlyList<string> ShownFilmNames => [.. _rows.Select(r => r.Name)];

    internal string ShownHeading => HeadingText.Text;

    internal bool IsUnreachableNoticeShown => UnreachableBar.IsOpen;

    internal bool IsListingFailedNoticeShown => ListingFailedBar.IsOpen;

    internal bool IsCountLineShown => SummaryText.Visibility == Visibility.Visible;

    // A row chosen as a click chooses it.
    internal void InvokeForReview(string displayName)
    {
        FilmRow row = _rows.FirstOrDefault(r => r.Name == displayName)
            ?? throw new InvalidOperationException($"The page shows no film named \"{displayName}\".");
        Open(row);
    }
}
