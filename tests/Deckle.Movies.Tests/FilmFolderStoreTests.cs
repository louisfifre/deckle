using Xunit;

namespace Deckle.Movies.Tests;

[Trait("Category", "integration")]
public sealed class FilmFolderStoreTests : IDisposable
{
    private readonly ScratchFolder _scratch = new();
    private string ModuleDirectory => Path.Combine(_scratch.Path, "module");

    public void Dispose() => _scratch.Dispose();

    [Fact]
    public void AddKeepsTheOrderAndNormalisesThePath()
    {
        var store = new FilmFolderStore(ModuleDirectory);
        string one = _scratch.Folder("One");
        string two = _scratch.Folder("Two");

        store.Add(one + Path.DirectorySeparatorChar);
        store.Add(two);

        Assert.Equal([one, two], store.Folders.Select(f => f.Path));
        Assert.Equal("One", store.Folders[0].Name);
    }

    [Fact]
    public void AddingAKnownFolderInAnotherCaseOrWithATrailingSeparatorReturnsTheKnownOne()
    {
        var store = new FilmFolderStore(ModuleDirectory);
        string folder = _scratch.Folder("Films");

        FilmFolder first = store.Add(folder);
        FilmFolder again = store.Add(folder.ToUpperInvariant() + Path.DirectorySeparatorChar);

        Assert.Same(first, again);
        Assert.Single(store.Folders);
    }

    [Fact]
    public void RemoveForgetsTheEntryAndLeavesTheFolderOnDisk()
    {
        var store = new FilmFolderStore(ModuleDirectory);
        string folder = _scratch.Folder("Films");
        store.Add(folder);

        Assert.True(store.Remove(folder.ToLowerInvariant()));
        Assert.False(store.Remove(folder));

        Assert.Empty(store.Folders);
        Assert.Null(store.Find(folder));
        Assert.True(Directory.Exists(folder));
    }

    [Fact]
    public void FindAnswersTheAddedFolderOrNull()
    {
        var store = new FilmFolderStore(ModuleDirectory);
        string folder = _scratch.Folder("Films");
        FilmFolder added = store.Add(folder);

        Assert.Same(added, store.Find(folder + Path.DirectorySeparatorChar));
        Assert.Null(store.Find(_scratch.Folder("Other")));
    }

    [Fact]
    public void FoldersAndTheirDatesSurviveANewInstance()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero));
        string folder = _scratch.Folder("Films");
        new FilmFolderStore(ModuleDirectory, clock).Add(folder);

        var reopened = new FilmFolderStore(ModuleDirectory);

        FilmFolder kept = Assert.Single(reopened.Folders);
        Assert.Equal(folder, kept.Path);
        Assert.Equal(clock.GetUtcNow(), kept.AddedAt);
        Assert.False(File.Exists(reopened.FilePath + ".tmp"));
    }

    [Fact]
    public void AnUnreadableFileIsKeptAsideAndTheStoreStartsEmpty()
    {
        Directory.CreateDirectory(ModuleDirectory);
        string file = Path.Combine(ModuleDirectory, FilmFolderStore.FileName);
        File.WriteAllText(file, "{ this is not json");

        var store = new FilmFolderStore(ModuleDirectory);

        Assert.Empty(store.Folders);
        Assert.Equal("{ this is not json", File.ReadAllText(file + ".bad"));
    }

    [Fact]
    public void ChangedIsRaisedByAnAddAndARemoveOnly()
    {
        var store = new FilmFolderStore(ModuleDirectory);
        string folder = _scratch.Folder("Films");
        int raised = 0;
        store.Changed += () => raised++;

        store.Add(folder);
        store.Add(folder);
        Assert.Equal(1, raised);

        store.Remove(folder);
        store.Remove(folder);
        Assert.Equal(2, raised);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
