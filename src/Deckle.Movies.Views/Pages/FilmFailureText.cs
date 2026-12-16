namespace Deckle.Movies.Views;

internal static class FilmFailureText
{
    public static string Of(FilmReadFailureKind kind) => MoviesText.Get(kind switch
    {
        FilmReadFailureKind.NotMatroska => "Failure_NotMatroska",
        FilmReadFailureKind.Damaged => "Failure_Damaged",
        FilmReadFailureKind.NoTrackList => "Failure_NoTrackList",
        FilmReadFailureKind.Unreadable => "Failure_Unreadable",
        FilmReadFailureKind.CoreMissing => "Failure_CoreMissing",
        _ => "Failure_CoreFailed",
    });
}
