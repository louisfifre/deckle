using Xunit;

namespace Deckle.Folders.Tests;

// The poster of a folder: the file folder.jpg, whatever the case of its name,
// directly in the folder and nowhere deeper.
[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class FolderPosterTests
{
    [Fact]
    public void AFolderHoldingFolderJpgHasItAsPoster()
    {
        using var scratch = new ScratchFolder();
        string poster = scratch.File("x", "film", "folder.jpg");

        Assert.Equal(poster, FolderPoster.Find(Path.GetDirectoryName(poster)!));
    }

    [Fact]
    public void TheNameIsMatchedWithoutRegardToCase()
    {
        using var scratch = new ScratchFolder();
        string poster = scratch.File("x", "film", "Folder.JPG");

        Assert.Equal(poster, FolderPoster.Find(Path.GetDirectoryName(poster)!), ignoreCase: true);
    }

    [Fact]
    public void APosterInASubFolderDoesNotCount()
    {
        using var scratch = new ScratchFolder();
        scratch.File("x", "film", "extras", "folder.jpg");

        Assert.Null(FolderPoster.Find(Path.Combine(scratch.Path, "film")));
    }

    [Fact]
    public void OtherImagesAreNotPosters()
    {
        using var scratch = new ScratchFolder();
        scratch.File("x", "film", "cover.jpg");
        scratch.File("x", "film", "photo.jpg");
        scratch.File("x", "film", "folder.png");

        Assert.Null(FolderPoster.Find(Path.Combine(scratch.Path, "film")));
    }

    [Fact]
    public void AFolderNamedFolderJpgIsNotAPoster()
    {
        using var scratch = new ScratchFolder();
        scratch.Folder("film", "folder.jpg");

        Assert.Null(FolderPoster.Find(Path.Combine(scratch.Path, "film")));
    }

    [Fact]
    public void AMissingFolderHasNoPosterAndDoesNotThrow()
    {
        using var scratch = new ScratchFolder();

        Assert.Null(FolderPoster.Find(Path.Combine(scratch.Path, "nowhere")));
    }
}
