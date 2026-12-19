using Xunit;

namespace Deckle.Hud.Tests;

[Trait("Category", "regression")]
public sealed class TopmostIntrusionTests
{
    [Fact]
    public void FindIntruder_IsNoneWhenOnlyTopmostWindowsAreAbove()
    {
        WindowAbove[] above = [new(1, Topmost: true), new(2, Topmost: true)];

        Assert.Equal(IntPtr.Zero, TopmostIntrusion.FindIntruder(above));
    }

    [Fact]
    public void FindIntruder_IsNoneWhenNothingIsAbove()
    {
        Assert.Equal(IntPtr.Zero, TopmostIntrusion.FindIntruder([]));
    }

    [Fact]
    public void FindIntruder_NamesTheNonTopmostWindowAbove()
    {
        WindowAbove[] above = [new(1, Topmost: true), new(7, Topmost: false), new(3, Topmost: true)];

        Assert.Equal((IntPtr)7, TopmostIntrusion.FindIntruder(above));
    }

    [Fact]
    public void FindIntruder_StopsReadingTheZOrderAtTheFirstIntruder()
    {
        int read = 0;
        IEnumerable<WindowAbove> Walk()
        {
            read++; yield return new WindowAbove(1, Topmost: false);
            read++; yield return new WindowAbove(2, Topmost: false);
        }

        TopmostIntrusion.FindIntruder(Walk());

        Assert.Equal(1, read);
    }
}
