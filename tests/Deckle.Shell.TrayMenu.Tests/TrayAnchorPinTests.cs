using Deckle.Shell.TrayMenu;
using Xunit;

namespace Deckle.Shell.TrayMenu.Tests;

public class TrayAnchorPinTests
{
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;

    private static readonly (int Left, int Top, int Right, int Bottom) Icon = (-16, 1560, 80, 1608);

    // Activation pushed the anchor onto the work area's edge and the menu
    // opened 80 px away from the icon.
    [Fact]
    [Trait("Category", "regression")]
    public void AMoveOffTheIconIsPutBackOnIt()
    {
        var held = TrayAnchorPin.Hold((64, 1560, 96, 48, SWP_NOZORDER | SWP_NOACTIVATE), Icon);

        Assert.Equal((-16, 1560, 96, 48, true), held);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void AMoveOntoTheIconIsLeftAlone()
    {
        var held = TrayAnchorPin.Hold((-16, 1560, 96, 48, SWP_NOZORDER | SWP_NOACTIVATE), Icon);

        Assert.Equal((-16, 1560, 96, 48, false), held);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void AMessageThatDoesNotMoveKeepsItsPosition()
    {
        var held = TrayAnchorPin.Hold((300, 200, 10, 10, SWP_NOMOVE | SWP_NOSIZE), Icon);

        Assert.Equal((300, 200, 10, 10, false), held);
    }
}
