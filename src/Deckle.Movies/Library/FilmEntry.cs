namespace Deckle.Movies;

public sealed record FilmEntry(string Path, string FolderPath, FilmReading Reading)
{
    public string FileName => System.IO.Path.GetFileName(Path);
}
