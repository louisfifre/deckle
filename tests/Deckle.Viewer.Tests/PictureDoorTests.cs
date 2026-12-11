using Deckle.Viewer.Door;
using Xunit;

namespace Deckle.Viewer.Tests;

// The kit's real door, mere_door.dll, called as the viewer calls it. Skipped
// on a machine that built without the door (MERE_DOOR_DLL unset).
[Trait("Category", "integration")]
public sealed class PictureDoorTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static void RequireDoor()
    {
        DoorState state = PictureDoor.Check();
        if (state == DoorState.Missing) Assert.Skip("mere_door.dll is not beside the tests: MERE_DOOR_DLL was not set at build.");
        Assert.Equal(DoorState.Ready, state);
    }

    [Fact]
    public void APngComesUprightAsPremultipliedBgra()
    {
        RequireDoor();
        DoorResult<DoorPicture> result = PictureDoor.Picture(Fixture("red_then_half_blue.png"), 0, 0);
        DoorPicture picture = Assert.IsType<DoorPicture>(result.Value);
        Assert.Equal(("png", 2, 1), (picture.Format, picture.Width, picture.Height));
        Assert.True(picture.IsWhole);
        // Opaque red, then blue at half alpha: BGRA, the colour multiplied by alpha.
        Assert.Equal(new byte[] { 0, 0, 255, 255, 128, 0, 0, 128 }, picture.Pixels);
    }

    [Fact]
    public void APictureAskedSmallerComesNoLarger()
    {
        RequireDoor();
        DoorPicture picture = PictureDoor.Picture(Fixture("red_then_half_blue.png"), 1, 0).Value!;
        Assert.Equal((1, 1, 2, 1), (picture.Width, picture.Height, picture.FullWidth, picture.FullHeight));
        Assert.Equal(4, picture.Pixels.Length);
    }

    [Fact]
    public void AMissingFileIsUnreadable()
    {
        RequireDoor();
        DoorResult<DoorPicture> result = PictureDoor.Picture(Fixture("missing.png"), 0, 0);
        Assert.Null(result.Value);
        Assert.Equal("unreadable", result.Failure!.Kind);
    }

    [Fact]
    public void TheFolderListsThePictureAmongItsNeighbours()
    {
        RequireDoor();
        DoorFolder folder = PictureDoor.Folder(Fixture("red_then_half_blue.png")).Value!;
        Assert.EndsWith("red_then_half_blue.png", folder.Files[folder.At]);
    }
}
