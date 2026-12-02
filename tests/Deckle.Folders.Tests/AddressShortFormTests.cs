using Xunit;

namespace Deckle.Folders.Tests;

// The drive and the current name the address field shows.
[Trait("Category", "unit")]
public sealed class AddressShortFormTests
{
    private static AddedFolder Added(string path) => new(path, DateTimeOffset.UnixEpoch);

    [Fact]
    public void AtAnAddedFolderTheDriveAndTheFolderShow()
    {
        AddressShortForm form = AddressShortForm.Of(FolderPlace.AtRoot(Added(@"C:\Code\Photos")));

        Assert.Equal(new AddressShortForm("C:", "Photos"), form);
    }

    [Fact]
    public void ThreeLevelsDownTheDriveAndTheCurrentFolderShow()
    {
        var place = new FolderPlace(Added(@"C:\Code\Photos"), @"C:\Code\Photos\2026\2026-06-14 Mariage");

        Assert.Equal(new AddressShortForm("C:", "2026-06-14 Mariage"), AddressShortForm.Of(place));
    }

    [Fact]
    public void AnAddedDriveRootHasNoDriveLabel()
    {
        AddressShortForm form = AddressShortForm.Of(FolderPlace.AtRoot(Added(@"D:\")));

        Assert.Null(form.DriveLabel);
        Assert.Equal("D:", form.CurrentName);
    }

    [Fact]
    public void AUncAddedFolderTakesItsShareAsTheDriveLabel()
    {
        var place = new FolderPlace(Added(@"\\server\share\Photos"), @"\\server\share\Photos\2026");

        Assert.Equal(new AddressShortForm(@"\\server\share", "2026"), AddressShortForm.Of(place));
    }

    [Fact]
    public void AnAddedUncShareRootHasNoDriveLabel()
    {
        Assert.Null(AddressShortForm.Of(FolderPlace.AtRoot(Added(@"\\server\share"))).DriveLabel);
    }
}
