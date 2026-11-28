namespace Deckle.Movies;

// The outcome of reading one film: what its file declares, or why it could not
// be read. Exactly one of the two is set.
public sealed record FilmReading(FilmDescription? Description, FilmReadFailure? Failure)
{
    public bool Succeeded => Description is not null;

    public static FilmReading Read(FilmDescription description) => new(description, null);

    public static FilmReading Failed(FilmReadFailure failure) => new(null, failure);
}

// Message is the core's own sentence: it may name nothing of the person's, but
// it stays out of the log all the same.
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
