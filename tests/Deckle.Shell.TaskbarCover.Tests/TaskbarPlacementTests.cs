using Deckle.Core;
using Deckle.Shell.TaskbarCover;
using Xunit;

namespace Deckle.Shell.TaskbarCover.Tests;

[Trait("Category", "unit")]
public class TaskbarPlacementTests
{
    private static NativeMethods.RECT Rect(int left, int top, int right, int bottom) =>
        new() { left = left, top = top, right = right, bottom = bottom };

    private static readonly NativeMethods.RECT Monitor = Rect(0, 0, 2560, 1440);

    private static NativeMethods.RECT Taskbar(TaskbarEdge edge) => edge switch
    {
        TaskbarEdge.Left  => Rect(0, 0, 44, 1440),
        TaskbarEdge.Right => Rect(2516, 0, 2560, 1440),
        TaskbarEdge.Top   => Rect(0, 0, 2560, 48),
        _                 => Rect(0, 1392, 2560, 1440),
    };

    private static TaskbarPlacement At(int left, int top) =>
        new(IntPtr.Zero, Rect(left, top, left + 48, top + 48), TaskbarEdge.Left, IntPtr.Zero, 1.0);

    [Theory]
    [InlineData(TaskbarEdge.Left)]
    [InlineData(TaskbarEdge.Top)]
    [InlineData(TaskbarEdge.Right)]
    [InlineData(TaskbarEdge.Bottom)]
    public void EdgeIsTheMonitorSideTheTaskbarHugs(TaskbarEdge edge)
    {
        Assert.Equal(edge, CoverGeometry.EdgeOf(Taskbar(edge), Monitor));
    }

    [Fact]
    public void EdgeOfASecondaryTaskbarIsReadAgainstItsOwnMonitor()
    {
        var secondaryMonitor = Rect(226, 2160, 2206, 3480);
        var secondaryTaskbar = Rect(226, 2160, 298, 3480);

        Assert.Equal(TaskbarEdge.Left, CoverGeometry.EdgeOf(secondaryTaskbar, secondaryMonitor));
        Assert.Equal(TaskbarEdge.Bottom, CoverGeometry.EdgeOf(Rect(226, 3408, 2206, 3480), secondaryMonitor));
    }

    [Fact]
    public void EdgeOfAnAutoHiddenTaskbarIsTheSideItSlidOff()
    {
        Assert.Equal(TaskbarEdge.Bottom, CoverGeometry.EdgeOf(Rect(0, 1438, 2560, 1486), Monitor));
        Assert.Equal(TaskbarEdge.Left,   CoverGeometry.EdgeOf(Rect(-42, 0, 2, 1440), Monitor));
        Assert.Equal(TaskbarEdge.Top,    CoverGeometry.EdgeOf(Rect(0, -46, 2560, 2), Monitor));
        Assert.Equal(TaskbarEdge.Right,  CoverGeometry.EdgeOf(Rect(2558, 0, 2602, 1440), Monitor));
    }

    [Fact]
    public void EdgeToleratesARectAPixelOffItsMonitor()
    {
        Assert.Equal(TaskbarEdge.Bottom, CoverGeometry.EdgeOf(Rect(0, 1391, 2560, 1439), Monitor));
        Assert.Equal(TaskbarEdge.Left,   CoverGeometry.EdgeOf(Rect(1, 0, 45, 1440), Monitor));
    }

    [Fact]
    public void DesktopOrderRunsTopToBottomThenLeftToRight()
    {
        var above       = At(2560, 0);
        var belowLeft   = At(0, 2160);
        var belowRight  = At(1980, 2160);

        Assert.True(TaskbarPlacement.CompareDesktopOrder(above, belowLeft) < 0);
        Assert.True(TaskbarPlacement.CompareDesktopOrder(belowLeft, belowRight) < 0);
        Assert.True(TaskbarPlacement.CompareDesktopOrder(belowRight, above) > 0);
        Assert.Equal(0, TaskbarPlacement.CompareDesktopOrder(above, above));
    }

    [Fact]
    public void DesktopOrderIsTheSameWhateverTheOrderTheWindowsCameIn()
    {
        var expected = new[] { At(2560, 0), At(0, 2160), At(1980, 2160) };

        var walked = new List<TaskbarPlacement> { expected[2], expected[0], expected[1] };
        walked.Sort(TaskbarPlacement.CompareDesktopOrder);

        Assert.Equal(expected, walked);
    }
}
