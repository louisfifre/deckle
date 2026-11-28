using Xunit;

namespace Deckle.Movies.Tests;

[Trait("Category", "integration")]
public sealed class FilmLibraryTests : IDisposable
{
    private readonly ScratchFolder _scratch = new();

    public void Dispose() => _scratch.Dispose();

    private static FilmFolder Folder(string path) => new(path, DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task ListAllKeepsEachFilmOnceWhenOneFolderNestsInAnother()
    {
        SampleFilms.Create(_scratch.Path);
        var library = new FilmLibrary();
        FilmFolder outer = Folder(_scratch.Path);
        FilmFolder inner = Folder(Path.Combine(_scratch.Path, "Drama"));

        FilmShelf shelf = await library.ListAllAsync([outer, inner], CancellationToken.None);

        Assert.Equal(SampleFilms.FilmCount, shelf.Films.Count);
        Assert.Equal(SampleFilms.FilmCount, shelf.Films.Select(f => f.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Empty(shelf.Unreachable);
        // A film belongs to the deepest folder that holds it.
        FilmEntry paperMoon = shelf.Films.Single(f => f.FileName == "Paper Moon Station.mkv");
        Assert.Equal(inner.Path, paperMoon.FolderPath);
        Assert.Equal(outer.Path, shelf.Films.Single(f => f.FileName == SampleFilms.HarbourLights).FolderPath);
    }

    [Fact]
    public async Task FilmsAreSortedByTheirDisplayNameAndTheBrokenOneIsUnreadable()
    {
        SampleFilms.Create(_scratch.Path);

        FilmShelf shelf = await new FilmLibrary().ListFolderAsync(Folder(_scratch.Path), CancellationToken.None);

        Assert.Equal(["broken", "Harbour Lights", "night-train-1987", "Paper Moon Station", "Snow Garden"],
            shelf.Films.Select(FilmSummary.DisplayName));
        Assert.Equal(SampleFilms.ReadableCount, shelf.Films.Count(f => f.Reading.Succeeded));
        Assert.Equal(FilmReadFailureKind.NotMatroska, shelf.Films.Single(f => f.FileName == SampleFilms.Broken).Reading.Failure!.Kind);
    }

    [Fact]
    public async Task AMissingFolderLandsInUnreachable()
    {
        SampleFilms.Create(_scratch.Path);
        FilmFolder present = Folder(_scratch.Path);
        FilmFolder absent = Folder(Path.Combine(_scratch.Path, "absent"));

        FilmShelf shelf = await new FilmLibrary().ListAllAsync([present, absent], CancellationToken.None);

        Assert.Equal([absent], shelf.Unreachable);
        Assert.Equal(SampleFilms.FilmCount, shelf.Films.Count);
    }

    [Fact]
    public async Task AFileRewrittenOnDiskIsReadAgain()
    {
        string path = Path.Combine(_scratch.Path, "film.mkv");
        MatroskaSampleWriter.Write(path, new SampleFilm("First", 60, [new SampleTrack(1, MatroskaSampleWriter.VideoTrackType, "V_X", Video: new SampleVideo(10, 10))]));
        var library = new FilmLibrary();
        FilmFolder folder = Folder(_scratch.Path);

        FilmShelf before = await library.ListFolderAsync(folder, CancellationToken.None);
        FilmShelf unchanged = await library.ListFolderAsync(folder, CancellationToken.None);
        MatroskaSampleWriter.Write(path, new SampleFilm("Second title", 60, [new SampleTrack(1, MatroskaSampleWriter.VideoTrackType, "V_X", Video: new SampleVideo(10, 10))]));
        FilmShelf after = await library.ListFolderAsync(folder, CancellationToken.None);

        Assert.Equal("First", before.Films.Single().Reading.Description!.Title);
        // Nothing changed on disk: the very same reading comes back.
        Assert.Same(before.Films.Single().Reading, unchanged.Films.Single().Reading);
        Assert.Equal("Second title", after.Films.Single().Reading.Description!.Title);
    }
}
