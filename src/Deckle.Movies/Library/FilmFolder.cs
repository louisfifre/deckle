using Deckle.Core;

namespace Deckle.Movies;

public sealed record FilmFolder(string Path, DateTimeOffset AddedAt)
{
    public string Name => FolderPaths.DisplayName(Path);
}
