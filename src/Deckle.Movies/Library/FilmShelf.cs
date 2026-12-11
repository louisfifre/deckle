namespace Deckle.Movies;

public sealed record FilmShelf(IReadOnlyList<FilmEntry> Films, IReadOnlyList<FilmFolder> Unreachable);
