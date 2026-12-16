using Xunit;

namespace Deckle.Folders.Tests;

[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class FolderListingTests
{
    [Fact]
    public void FoldersComeFirstThenFilesEachInNumberAwareNameOrder()
    {
        using var scratch = new ScratchFolder();
        scratch.File("x", "note 10.md");
        scratch.File("x", "note 2.md");
        scratch.Folder("zeta");
        scratch.Folder("Alpha");

        FolderListingResult listing = FolderListing.List(scratch.Path);

        Assert.True(listing.Succeeded);
        Assert.Equal(["Alpha", "zeta", "note 2.md", "note 10.md"], listing.Entries.Select(e => e.Name));
    }

    [Fact]
    public void AFileCarriesItsSizeAndAFolderNone()
    {
        using var scratch = new ScratchFolder();
        scratch.File("12345", "a.txt");
        scratch.Folder("sub");

        FolderListingResult listing = FolderListing.List(scratch.Path);

        Assert.Null(listing.Entries.Single(e => e.Name == "sub").Size);
        Assert.Equal(5, listing.Entries.Single(e => e.Name == "a.txt").Size);
    }

    [Fact]
    public void HiddenItemsAreLeftOut()
    {
        using var scratch = new ScratchFolder();
        string hidden = scratch.File("x", "hidden.txt");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        scratch.File("x", "shown.txt");

        Assert.Equal(["shown.txt"], FolderListing.List(scratch.Path).Entries.Select(e => e.Name));
    }

    [Fact]
    public void AFolderThatIsGoneSaysSo()
    {
        using var scratch = new ScratchFolder();

        FolderListingResult listing = FolderListing.List(Path.Combine(scratch.Path, "gone"));

        Assert.Equal(FolderListingFailure.NotFound, listing.Failure);
        Assert.Empty(listing.Entries);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AFolderWindowsRefusesToListSaysSoRatherThanEmpty()
    {
        using var scratch = new ScratchFolder();
        string refused = scratch.Folder("refused");
        scratch.File("x", "refused", "inside.txt");

        using (DenyListing.On(refused))
        {
            FolderListingResult listing = FolderListing.List(refused);

            Assert.Equal(FolderListingFailure.AccessDenied, listing.Failure);
            Assert.Empty(listing.Entries);
        }
    }

    [Fact]
    public void ARefusedSubFolderStillListsInItsParent()
    {
        using var scratch = new ScratchFolder();
        string refused = scratch.Folder("refused");
        scratch.File("x", "shown.txt");

        using (DenyListing.On(refused))
        {
            FolderListingResult listing = FolderListing.List(scratch.Path);

            Assert.True(listing.Succeeded);
            Assert.Equal(["refused", "shown.txt"], listing.Entries.Select(e => e.Name));
        }
    }

    [Fact]
    public void AFileInPlaceOfTheFolderReadsAsAFolderThatIsNotThere()
    {
        using var scratch = new ScratchFolder();
        string file = scratch.File("x", "not-a-folder.txt");

        Assert.Equal(FolderListingFailure.NotFound, FolderListing.List(file).Failure);
    }

    [Fact]
    public void AnEmptyFolderListsNothingAndSucceeds()
    {
        using var scratch = new ScratchFolder();
        string empty = scratch.Folder("empty");

        FolderListingResult listing = FolderListing.List(empty);

        Assert.True(listing.Succeeded);
        Assert.Empty(listing.Entries);
    }

    [Fact]
    public void TheSampleFolderHoldsAnEmptyFolderAndAFileWithAVeryLongName()
    {
        using var scratch = new ScratchFolder();

        string root = SampleFolder.Create(scratch.Path);
        FolderListingResult listing = FolderListing.List(root);

        Assert.Contains(listing.Entries, e => e.IsFolder && e.Name == SampleFolder.EmptyFolderName);
        Assert.Empty(FolderListing.List(Path.Combine(root, SampleFolder.EmptyFolderName)).Entries);
        Assert.Contains(listing.Entries, e => !e.IsFolder && e.Name == SampleFolder.LongFileName);
        Assert.True(SampleFolder.LongFileName.Length > 100);
    }

    [Fact]
    public void TheSampleFolderHoldsFoldersAndFilesOfSeveralSizes()
    {
        using var scratch = new ScratchFolder();

        string root = SampleFolder.Create(scratch.Path);
        FolderListingResult listing = FolderListing.List(root);

        Assert.Contains(listing.Entries, e => e.IsFolder);
        Assert.Contains(listing.Entries, e => e.Size > 1024 * 1024);
        Assert.Contains(listing.Entries, e => e.Size is > 0 and < 1024 * 1024);
        Assert.NotEmpty(FolderListing.Subfolders(Path.Combine(root, "Photos")));
    }

    [Fact]
    public void TreeChildrenAreTheSubFoldersAloneInNameOrder()
    {
        using var scratch = new ScratchFolder();
        scratch.Folder("zeta");
        scratch.Folder("dir 10");
        scratch.Folder("dir 2");
        scratch.Folder("Alpha");
        scratch.File("x", "file.txt");

        FolderListingResult children = FolderListing.ListFolders(scratch.Path);

        Assert.True(children.Succeeded);
        Assert.Equal(["Alpha", "dir 2", "dir 10", "zeta"], children.Entries.Select(e => e.Name));
    }

    [Fact]
    public void TreeChildrenLeaveOutHiddenFolders()
    {
        using var scratch = new ScratchFolder();
        string hidden = scratch.Folder("hidden");
        scratch.Folder("shown");
        File.SetAttributes(hidden, FileAttributes.Hidden | FileAttributes.Directory);

        Assert.Equal(["shown"], FolderListing.ListFolders(scratch.Path).Entries.Select(e => e.Name));
    }

    [Fact]
    public void AnUnreadableFolderGivesNoTreeChildrenAndNoException()
    {
        using var scratch = new ScratchFolder();
        string refused = scratch.Folder("refused");
        scratch.Folder("refused", "inside");

        using (DenyListing.On(refused))
        {
            FolderListingResult children = FolderListing.ListFolders(refused);

            Assert.Equal(FolderListingFailure.AccessDenied, children.Failure);
            Assert.Empty(children.Entries);
        }
        Assert.Equal(FolderListingFailure.NotFound,
            FolderListing.ListFolders(Path.Combine(scratch.Path, "gone")).Failure);
    }
}
