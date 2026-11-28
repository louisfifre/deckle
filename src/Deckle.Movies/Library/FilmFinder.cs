namespace Deckle.Movies;

// Finds the films of a folder: every Matroska file beneath it, subfolders
// included, by name and not by content, so listing a folder reads no file.
public static class FilmFinder
{
    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = true,
        // A subfolder the person cannot open is left out, not an error of the whole folder.
        IgnoreInaccessible = true,
        MatchCasing = MatchCasing.CaseInsensitive,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    public static FilmFolderListing List(string folder, CancellationToken ct)
    {
        if (!Directory.Exists(folder)) return new FilmFolderListing(FolderReach.Missing, []);

        var films = new List<string>();
        try
        {
            foreach (string film in Directory.EnumerateFiles(folder, "*.mkv", Options))
            {
                ct.ThrowIfCancellationRequested();
                films.Add(film);
            }
        }
        catch (UnauthorizedAccessException)
        {
            return new FilmFolderListing(FolderReach.Denied, []);
        }
        catch (DirectoryNotFoundException)
        {
            // Removed between the check and the walk.
            return new FilmFolderListing(FolderReach.Missing, []);
        }

        // By file name, not by path, so films of different subfolders interleave.
        films.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(Path.GetFileName(a), Path.GetFileName(b)));
        return new FilmFolderListing(FolderReach.Reachable, films);
    }
}

public sealed record FilmFolderListing(FolderReach Reach, IReadOnlyList<string> Films);

public enum FolderReach
{
    Reachable,
    Missing,
    Denied,
}
