namespace Deckle.Movies;

public sealed record FilmReading(FilmDescription? Description, FilmReadFailure? Failure)
{
    public bool Succeeded => Description is not null;

    public static FilmReading Read(FilmDescription description) => new(description, null);

    public static FilmReading Failed(FilmReadFailure failure) => new(null, failure);
}

public sealed record FilmReadFailure(FilmReadFailureKind Kind, string Message);

public enum FilmReadFailureKind
{
    Unreadable,
    NotMatroska,
    Damaged,
    NoTrackList,
    CoreFailed,
    CoreMissing,
}
