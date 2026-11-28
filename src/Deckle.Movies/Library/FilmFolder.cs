using Deckle.Core;

namespace Deckle.Movies;

// A folder the person added: Deckle Movies lists the films beneath it.
public sealed record FilmFolder(string Path, DateTimeOffset AddedAt)
{
    // The folder's own name; a drive root shows as "D:".
    public string Name => FolderPaths.DisplayName(Path);
}
