using Xunit;
using Deckle.Core;

namespace Deckle.Folders.Tests;

// Marking a photo changes nothing on the disk next to it, and the marks come
// back when the folder is opened again.
[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class PhotoMarkStoreTests
{
    [Fact]
    public void MarkingChangesNothingInThePhotoFolder()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        string photo = scratch.File("x", "Shoot", "DSC_0001.NEF");
        DateTime written = File.GetLastWriteTimeUtc(photo);
        var store = new PhotoMarkStore(scratch.Folder("data"), shoot);

        store.Mark("DSC_0001.NEF", PhotoMark.Delete);

        Assert.Equal([photo], Directory.GetFileSystemEntries(shoot));
        Assert.Equal(written, File.GetLastWriteTimeUtc(photo));
        Assert.False(FolderPaths.IsInside(shoot, store.FilePath));
    }

    [Fact]
    public void TheMarksComeBackWhenTheFolderIsOpenedAgain()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");

        var store = new PhotoMarkStore(data, shoot);
        store.Mark(["a.NEF", "b.NEF"], PhotoMark.Keep);
        store.Mark("c.NEF", PhotoMark.Delete);
        store.Mark("b.NEF", PhotoMark.None);

        var reread = new PhotoMarkStore(data, shoot);
        Assert.Equal(PhotoMark.Keep, reread.MarkOf("A.nef"));
        Assert.Equal(PhotoMark.None, reread.MarkOf("b.NEF"));
        Assert.Equal(PhotoMark.Delete, reread.MarkOf("c.NEF"));
    }

    [Fact]
    public void EachFolderKeepsItsOwnMarks()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");

        new PhotoMarkStore(data, scratch.Folder("A")).Mark("x.jpg", PhotoMark.Keep);

        Assert.Equal(PhotoMark.None, new PhotoMarkStore(data, scratch.Folder("B")).MarkOf("x.jpg"));
    }

    [Fact]
    public void TheCountersCountTheFolderAsItIs()
    {
        using var scratch = new ScratchFolder();
        var store = new PhotoMarkStore(scratch.Folder("data"), scratch.Folder("Shoot"));
        store.Mark("a.NEF", PhotoMark.Keep);
        store.Mark("b.NEF", PhotoMark.Delete);
        store.Mark("gone.NEF", PhotoMark.Delete);
        PhotoFile[] photos = [Photo("a.NEF"), Photo("b.NEF"), Photo("c.NEF"), Photo("d.NEF")];

        Assert.Equal(new MarkCounts(Unmarked: 2, Keep: 1, Delete: 1), store.Count(photos));
    }

    [Fact]
    public void AGestureThatChangesNothingRaisesNothing()
    {
        using var scratch = new ScratchFolder();
        var store = new PhotoMarkStore(scratch.Folder("data"), scratch.Folder("Shoot"));
        store.Mark("a.NEF", PhotoMark.Keep);
        int changes = 0;
        store.Changed += () => changes++;

        store.Mark("a.NEF", PhotoMark.Keep);
        store.Mark("b.NEF", PhotoMark.None);

        Assert.Equal(0, changes);
    }

    [Fact]
    public void ABrokenFileIsSetAsideAndTheFolderOpensUnmarked()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        var first = new PhotoMarkStore(data, shoot);
        first.Mark("a.NEF", PhotoMark.Keep);
        File.WriteAllText(first.FilePath, "{ not json");

        var reread = new PhotoMarkStore(data, shoot);

        Assert.Equal(PhotoMark.None, reread.MarkOf("a.NEF"));
        Assert.True(File.Exists(first.FilePath + ".bad"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ADamagedFileIsReportedSoTheViewCanSayWhyTheCountersReadZero()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        var first = new PhotoMarkStore(data, shoot);
        first.Mark("a.NEF", PhotoMark.Keep);
        Assert.False(first.LoadDamaged);
        File.WriteAllText(first.FilePath, "{ not json");

        var reread = new PhotoMarkStore(data, shoot);

        Assert.True(reread.LoadDamaged);
        Assert.True(File.Exists(first.FilePath + ".bad"));
        Assert.False(new PhotoMarkStore(data, scratch.Folder("Other")).LoadDamaged);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AFailedSaveIsReportedUntilASaveSucceeds()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        // A file where the store's directory should be: the save cannot create it.
        string blocker = Path.Combine(data, PhotoMarkStore.DirectoryName);
        File.WriteAllText(blocker, "in the way");
        var store = new PhotoMarkStore(data, scratch.Folder("Shoot"));
        int raised = 0;
        store.SaveFailedChanged += () => raised++;

        store.Mark("a.NEF", PhotoMark.Keep);

        Assert.True(store.SaveFailed);
        Assert.Equal(PhotoMark.Keep, store.MarkOf("a.NEF"));
        Assert.Equal(1, raised);

        File.Delete(blocker);
        store.Mark("b.NEF", PhotoMark.Delete);

        Assert.False(store.SaveFailed);
        Assert.Equal(2, raised);
    }

    private static PhotoFile Photo(string name) => new(name, Path.Combine("C:\\Shoot", name), 1, DateTime.Now);
}
