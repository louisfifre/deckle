namespace Deckle.Movies;

// A film of an added folder and what reading its file gave.
public sealed record FilmEntry(string Path, string FolderPath, FilmReading Reading)
{
    // The name with its extension.
    public string FileName => System.IO.Path.GetFileName(Path);
}
