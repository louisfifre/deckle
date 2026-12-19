using Deckle.Hud;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Xunit;

namespace Deckle.Hud.Tests;

[Trait("Category", "unit")]
public sealed class ThemeFollowTests
{
    [Theory]
    [InlineData(ElementTheme.Light, ElementTheme.Dark, ElementTheme.Light)]
    [InlineData(ElementTheme.Dark, ElementTheme.Light, ElementTheme.Dark)]
    [InlineData(ElementTheme.Default, ElementTheme.Dark, ElementTheme.Dark)]
    [InlineData(ElementTheme.Default, ElementTheme.Light, ElementTheme.Light)]
    public void ExpectedThemeIsTheChosenOneOrTheSystemsWhenFollowingIt(ElementTheme chosen, ElementTheme system, ElementTheme expected)
        => Assert.Equal(expected, ThemeFollow.Expected(chosen, system));

    [Fact]
    public void ASurfaceInTheExpectedThemeIsOk()
    {
        var dark = new ThemeReading(ElementTheme.Dark, SystemBackdropTheme.Dark);
        Assert.Equal(ThemeFollowOutcome.Ok, ThemeFollow.Decide(ElementTheme.Dark, dark, dark));
    }

    [Fact]
    public void AStaleSurfaceThatTheRepairBringsBackIsRepaired()
    {
        var stale = new ThemeReading(ElementTheme.Light, SystemBackdropTheme.Light);
        var fixedUp = new ThemeReading(ElementTheme.Dark, SystemBackdropTheme.Dark);
        Assert.Equal(ThemeFollowOutcome.Repaired, ThemeFollow.Decide(ElementTheme.Dark, stale, fixedUp));
    }

    [Fact]
    public void AStaleSurfaceTheRepairLeavesWrongFailed()
    {
        var stale = new ThemeReading(ElementTheme.Dark, SystemBackdropTheme.Light);
        Assert.Equal(ThemeFollowOutcome.Failed, ThemeFollow.Decide(ElementTheme.Dark, stale, stale));
    }
}

[Trait("Category", "regression")]
public sealed class ThemeFollowMaterialRegressionTests
{
    [Fact]
    public void AMaterialLeftInTheStartingThemeUnderARethemedContentIsAMiss()
    {
        var reading = new ThemeReading(ElementTheme.Dark, SystemBackdropTheme.Light);
        Assert.False(ThemeFollow.Matches(ElementTheme.Dark, reading));
    }

    [Fact]
    public void AMaterialNeverGivenAThemeIsAMiss()
    {
        var reading = new ThemeReading(ElementTheme.Light, SystemBackdropTheme.Default);
        Assert.False(ThemeFollow.Matches(ElementTheme.Light, reading));
    }
}
