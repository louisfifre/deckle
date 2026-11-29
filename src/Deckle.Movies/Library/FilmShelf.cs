namespace Deckle.Movies;

// What a listing answers: the films, and the added folders that could not be
// listed (missing or denied) so the window can say so.
public sealed record FilmShelf(IReadOnlyList<FilmEntry> Films, IReadOnlyList<FilmFolder> Unreachable);
