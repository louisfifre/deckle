using Xunit;

namespace Deckle.Folders.Tests;

[Trait("Category", "unit")]
public sealed class PhotoFormatsTests
{
    [Theory]
    [InlineData("DSC_0217.NEF", true, true)]
    [InlineData("IMG_0001.CR3", true, true)]
    [InlineData("IMG_0001.cr2", true, true)]
    [InlineData("P1000001.RW2", true, true)]
    [InlineData("DSCF0001.RAF", true, true)]
    [InlineData("IMG_0001.DNG", true, true)]
    [InlineData("DSC_0217.JPG", true, false)]
    [InlineData("IMG_0001.HEIC", true, false)]
    [InlineData("scan.tiff", true, false)]
    [InlineData("capture.png", false, false)]
    [InlineData("DSC_0217.NEF.xmp", false, false)]
    [InlineData("notes.txt", false, false)]
    [InlineData("noextension", false, false)]
    public void APhotoIsKnownByItsExtension(string name, bool photo, bool raw)
    {
        Assert.Equal(photo, PhotoFormats.IsPhoto(name));
        Assert.Equal(raw, PhotoFormats.IsRaw(name));
    }
}

[Trait("Category", "unit")]
public sealed class VideoFormatsTests
{
    [Theory]
    [InlineData("clip.mp4", true)]
    [InlineData("CLIP.MOV", true)]
    [InlineData("rush.mkv", true)]
    [InlineData("old.avi", true)]
    [InlineData("web.webm", true)]
    [InlineData("itunes.m4v", true)]
    [InlineData("phone.3gp", true)]
    [InlineData("phone.3g2", true)]
    [InlineData("DSC_0217.NEF", false)]
    [InlineData("clip.mp4.xmp", false)]
    [InlineData("notes.txt", false)]
    public void AVideoIsKnownByItsExtension(string name, bool video)
    {
        Assert.Equal(video, PhotoFormats.IsVideo(name));
        Assert.Equal(video || PhotoFormats.IsPhoto(name), PhotoFormats.IsMedia(name));
        Assert.False(PhotoFormats.IsPhoto(name) && video);
    }
}

// The photo tool lists the photos of the folder it is in, nothing else.
[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class PhotoFolderTests
{
    [Fact]
    public void OnlyThePhotosOfTheFolderItselfAreListed()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "DSC_0002.NEF");
        scratch.File("x", "Shoot", "DSC_0002.NEF.xmp");
        scratch.File("x", "Shoot", "DSC_0010.JPG");
        scratch.File("x", "Shoot", "notes.txt");
        scratch.File("x", "Shoot", "Exports", "DSC_0001.jpg");

        PhotoFolderResult result = PhotoFolder.List(shoot);

        Assert.True(result.Succeeded);
        Assert.Equal(["DSC_0002.NEF", "DSC_0010.JPG"], result.Photos.Select(p => p.Name));
        Assert.True(result.Photos[0].IsRaw);
        Assert.False(result.Photos[1].IsRaw);
    }

    [Fact]
    public void TheVideosOfTheFolderAreListedAmongItsPhotosInOneOrder()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "IMG_0003.JPG");
        scratch.File("x", "Shoot", "IMG_0002.mp4");
        scratch.File("x", "Shoot", "IMG_0001.HEIC");
        scratch.File("x", "Shoot", "IMG_0004.MOV");
        scratch.File("x", "Shoot", "IMG_0002.mp4.xmp");
        scratch.File("x", "Shoot", "Clips", "inner.mp4");

        PhotoFolderResult result = PhotoFolder.List(shoot);

        Assert.True(result.Succeeded);
        Assert.Equal(["IMG_0001.HEIC", "IMG_0002.mp4", "IMG_0003.JPG", "IMG_0004.MOV"], result.Photos.Select(p => p.Name));
        Assert.Equal([false, true, false, true], result.Photos.Select(p => p.IsVideo));
    }

    [Fact]
    public void AVideoIsCountedAndMarkedLikeAPhoto()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "a.JPG");
        scratch.File("x", "Shoot", "b.mp4");
        scratch.File("x", "Shoot", "c.mkv");
        var marks = new PhotoMarkStore(scratch.Folder("module"), shoot);
        marks.Mark("b.mp4", PhotoMark.Keep);
        marks.Mark("c.mkv", PhotoMark.Delete);

        Assert.Equal(new MarkCounts(Unmarked: 1, Keep: 1, Delete: 1), marks.Count(PhotoFolder.List(shoot).Photos));
    }

    [Fact]
    public void AFolderThatIsGoneSaysSo()
    {
        using var scratch = new ScratchFolder();

        PhotoFolderResult result = PhotoFolder.List(Path.Combine(scratch.Path, "gone"));

        Assert.Equal(FolderListingFailure.NotFound, result.Failure);
        Assert.Empty(result.Photos);
    }
}
