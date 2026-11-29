using Xunit;

namespace Deckle.Movies.Tests;

[Trait("Category", "integration")]
public sealed class FilmFinderTests : IDisposable
{
    private readonly ScratchFolder _scratch = new();

    public void Dispose() => _scratch.Dispose();

    private static string[] Names(FilmFolderListing listing) => [.. listing.Films.Select(Path.GetFileName)!];

    [Fact]
    public void FindsMkvInAnyCaseAndInSubfolders()
    {
        _scratch.File("", "a.mkv");
        _scratch.File("", "Sub", "b.MKV");
        _scratch.File("", "Sub", "Deeper", "c.Mkv");

        FilmFolderListing listing = FilmFinder.List(_scratch.Path, CancellationToken.None);

        Assert.Equal(FolderReach.Reachable, listing.Reach);
        Assert.Equal(["a.mkv", "b.MKV", "c.Mkv"], Names(listing));
    }

    [Fact]
    public void IgnoresOtherFilesAndHiddenOnes()
    {
        _scratch.File("", "film.mkv");
        _scratch.File("", "notes.txt");
        _scratch.File("", "film.mkv.bak");
        _scratch.File("", "other.mp4");
        string hidden = _scratch.File("", "secret.mkv");
        File.SetAttributes(hidden, FileAttributes.Hidden);

        FilmFolderListing listing = FilmFinder.List(_scratch.Path, CancellationToken.None);

        Assert.Equal(["film.mkv"], Names(listing));
    }

    [Fact]
    public void SortsByFileNameWithoutRegardToCaseOrFolder()
    {
        _scratch.File("", "b.mkv");
        _scratch.File("", "Z", "C.mkv");
        _scratch.File("", "A", "d.mkv");
        _scratch.File("", "a.mkv");

        FilmFolderListing listing = FilmFinder.List(_scratch.Path, CancellationToken.None);

        Assert.Equal(["a.mkv", "b.mkv", "C.mkv", "d.mkv"], Names(listing));
    }

    [Fact]
    public void AnAbsentFolderIsMissing()
    {
        FilmFolderListing listing = FilmFinder.List(Path.Combine(_scratch.Path, "absent"), CancellationToken.None);

        Assert.Equal(FolderReach.Missing, listing.Reach);
        Assert.Empty(listing.Films);
    }

    [Fact]
    public void ACancelledListingStops()
    {
        _scratch.File("", "a.mkv");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => FilmFinder.List(_scratch.Path, cts.Token));
    }
}
