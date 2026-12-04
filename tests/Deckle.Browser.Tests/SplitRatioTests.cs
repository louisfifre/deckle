using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class SplitRatioTests
{
    [Theory]
    [InlineData(0.1, 0.25)]
    [InlineData(0.25, 0.25)]
    [InlineData(0.6, 0.6)]
    [InlineData(0.75, 0.75)]
    [InlineData(0.9, 0.75)]
    [InlineData(double.NaN, 0.5)]
    public void ARatioStaysWithinTheBounds(double asked, double expected) =>
        Assert.Equal(expected, SplitRatio.Clamp(asked));

    [Theory]
    [InlineData(500, 1000, 0.5)]
    [InlineData(300, 1000, 0.3)]
    [InlineData(50, 1000, 0.25)]
    [InlineData(990, 1000, 0.75)]
    [InlineData(-20, 1000, 0.25)]
    [InlineData(400, 0, 0.5)]
    public void ADragSetsTheShareFromWhereTheDividerIs(double centre, double width, double expected) =>
        Assert.Equal(expected, SplitRatio.FromDrag(centre, width), 6);

    [Theory]
    [InlineData(0.5, 1, 0.55)]
    [InlineData(0.5, -1, 0.45)]
    [InlineData(0.72, 1, 0.75)]
    [InlineData(0.75, 1, 0.75)]
    [InlineData(0.27, -1, 0.25)]
    [InlineData(0.25, -1, 0.25)]
    public void AKeyMovesTheDividerByFivePercentWithinTheBounds(double from, int direction, double expected) =>
        Assert.Equal(expected, SplitRatio.Nudge(from, direction), 6);

    [Fact]
    public void RepeatedStepsDoNotDriftFromTheMiddle()
    {
        double ratio = SplitRatio.Default;
        for (int i = 0; i < 3; i++) ratio = SplitRatio.Nudge(ratio, 1);
        for (int i = 0; i < 3; i++) ratio = SplitRatio.Nudge(ratio, -1);
        Assert.Equal(SplitRatio.Default, ratio, 6);
    }
}
