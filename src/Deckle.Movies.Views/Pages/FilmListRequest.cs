namespace Deckle.Movies.Views;

// What a film list page is asked to show, given as the navigation parameter:
// the heading, the folder it lists (null for All films) and the window's own
// store and library, so the page reads no static state.
internal sealed record FilmListRequest(
    string Heading, FilmFolder? Folder, FilmFolderStore Store, FilmLibrary Library);
