using Xunit;
using Deckle.Core;

namespace Deckle.Folders.Tests;

// Marking a photo changes nothing on the disk next to it, and the marks come
// back when the folder is opened again.
[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class FileMarkStoreTests
{
    [Fact]
    public void MarkingChangesNothingInThePhotoFolder()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        string photo = scratch.File("x", "Shoot", "DSC_0001.NEF");
        DateTime written = File.GetLastWriteTimeUtc(photo);
        var store = new FileMarkStore(scratch.Folder("data"), shoot);

        store.Mark("DSC_0001.NEF", FileMark.Delete);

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

        var store = new FileMarkStore(data, shoot);
        store.Mark(["a.NEF", "b.NEF"], FileMark.Keep);
        store.Mark("c.NEF", FileMark.Delete);
        store.Mark("b.NEF", FileMark.None);

        var reread = new FileMarkStore(data, shoot);
        Assert.Equal(FileMark.Keep, reread.MarkOf("A.nef"));
        Assert.Equal(FileMark.None, reread.MarkOf("b.NEF"));
        Assert.Equal(FileMark.Delete, reread.MarkOf("c.NEF"));
    }

    [Fact]
    public void EachFolderKeepsItsOwnMarks()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");

        new FileMarkStore(data, scratch.Folder("A")).Mark("x.jpg", FileMark.Keep);

        Assert.Equal(FileMark.None, new FileMarkStore(data, scratch.Folder("B")).MarkOf("x.jpg"));
    }

    [Fact]
    public void TheCountersCountTheFolderAsItIs()
    {
        using var scratch = new ScratchFolder();
        var store = new FileMarkStore(scratch.Folder("data"), scratch.Folder("Shoot"));
        store.Mark("a.NEF", FileMark.Keep);
        store.Mark("b.NEF", FileMark.Delete);
        store.Mark("gone.NEF", FileMark.Delete);
        PhotoFile[] photos = [Photo("a.NEF"), Photo("b.NEF"), Photo("c.NEF"), Photo("d.NEF")];

        Assert.Equal(new MarkCounts(Unmarked: 2, Keep: 1, Delete: 1), store.Count(photos));
    }

    [Fact]
    public void AMarkOnAnyTypeOfFileIsKeptAndReadBack()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string folder = scratch.Folder("Papers");
        var store = new FileMarkStore(data, folder);

        store.Mark("notes.txt", FileMark.Delete);
        store.Mark("contract.pdf", FileMark.Keep);

        var reread = new FileMarkStore(data, folder);
        Assert.Equal(FileMark.Delete, reread.MarkOf("notes.txt"));
        Assert.Equal(FileMark.Keep, reread.MarkOf("contract.pdf"));
        Assert.Equal(FileMark.None, reread.MarkOf("other.docx"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AFileWrittenWhenOnlyPhotosWereMarkedStillReads()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        string path = new FileMarkStore(data, shoot).FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{\n  \"Version\": 1,\n  \"Folder\": \"x\",\n  \"Marks\": {\n    \"a.jpg\": \"keep\",\n    \"b.NEF\": \"delete\"\n  }\n}");

        var store = new FileMarkStore(data, shoot);

        Assert.False(store.LoadDamaged);
        Assert.Equal(FileMark.Keep, store.MarkOf("a.jpg"));
        Assert.Equal(FileMark.Delete, store.MarkOf("b.NEF"));
    }

    [Fact]
    public void AGestureThatChangesNothingRaisesNothing()
    {
        using var scratch = new ScratchFolder();
        var store = new FileMarkStore(scratch.Folder("data"), scratch.Folder("Shoot"));
        store.Mark("a.NEF", FileMark.Keep);
        int changes = 0;
        store.Changed += () => changes++;

        store.Mark("a.NEF", FileMark.Keep);
        store.Mark("b.NEF", FileMark.None);

        Assert.Equal(0, changes);
    }

    [Fact]
    public void ABrokenFileIsSetAsideAndTheFolderOpensUnmarked()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        var first = new FileMarkStore(data, shoot);
        first.Mark("a.NEF", FileMark.Keep);
        File.WriteAllText(first.FilePath, "{ not json");

        var reread = new FileMarkStore(data, shoot);

        Assert.Equal(FileMark.None, reread.MarkOf("a.NEF"));
        Assert.True(File.Exists(first.FilePath + ".bad"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ADamagedFileIsReportedSoTheViewCanSayWhyTheCountersReadZero()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        var first = new FileMarkStore(data, shoot);
        first.Mark("a.NEF", FileMark.Keep);
        Assert.False(first.LoadDamaged);
        File.WriteAllText(first.FilePath, "{ not json");

        var reread = new FileMarkStore(data, shoot);

        Assert.True(reread.LoadDamaged);
        Assert.True(File.Exists(first.FilePath + ".bad"));
        Assert.False(new FileMarkStore(data, scratch.Folder("Other")).LoadDamaged);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AFailedSaveIsReportedUntilASaveSucceeds()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        // A file where the store's directory should be: the save cannot create it.
        string blocker = Path.Combine(data, FileMarkStore.DirectoryName);
        File.WriteAllText(blocker, "in the way");
        var store = new FileMarkStore(data, scratch.Folder("Shoot"));
        int raised = 0;
        store.SaveFailedChanged += () => raised++;

        store.Mark("a.NEF", FileMark.Keep);

        Assert.True(store.SaveFailed);
        Assert.Equal(FileMark.Keep, store.MarkOf("a.NEF"));
        Assert.Equal(1, raised);

        File.Delete(blocker);
        store.Mark("b.NEF", FileMark.Delete);

        Assert.False(store.SaveFailed);
        Assert.Equal(2, raised);
    }

    private static PhotoFile Photo(string name) => new(name, Path.Combine("C:\\Code\\Shoot", name), 1, DateTime.Now);
}
