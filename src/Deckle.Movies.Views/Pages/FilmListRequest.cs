namespace Deckle.Movies.Views;

internal sealed record FilmListRequest(
    string Heading, FilmFolder? Folder, FilmFolderStore Store, FilmLibrary Library);
