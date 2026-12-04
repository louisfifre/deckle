using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class CaptionContrastTests
{
    private static readonly CaptionColour White = new(255, 255, 255);
    private static readonly CaptionColour Black = new(0, 0, 0);

    [Fact]
    public void LuminanceRunsFromBlackToWhite()
    {
        Assert.Equal(0, Black.Luminance, 6);
        Assert.Equal(1, White.Luminance, 6);
    }

    [Fact]
    public void BlackOnWhiteIsTwentyOneToOne() => Assert.Equal(21, White.ContrastWith(Black), 6);

    [Theory]
    [InlineData(255, 255, 255, 0)]
    [InlineData(0, 0, 0, 255)]
    [InlineData(30, 144, 255, 255)]
    [InlineData(18, 18, 18, 255)]
    [InlineData(255, 215, 0, 0)]
    [InlineData(25, 25, 112, 255)]
    [InlineData(128, 128, 128, 255)]
    [InlineData(160, 160, 160, 0)]
    public void TheForegroundIsTheOneThatReadsBetter(byte r, byte g, byte b, byte expected)
    {
        CaptionColour foreground = new CaptionColour(r, g, b).Foreground;
        Assert.Equal(new CaptionColour(expected, expected, expected), foreground);
    }

    [Theory]
    [InlineData(30, 144, 255)]
    [InlineData(255, 255, 255)]
    [InlineData(0, 0, 0)]
    [InlineData(200, 40, 40)]
    public void TheForegroundContrastsAtLeastThreeToOne(byte r, byte g, byte b)
    {
        var ground = new CaptionColour(r, g, b);
        Assert.True(ground.ContrastWith(ground.Foreground) >= 3);
    }

    [Fact]
    public void TheHoverMovesTowardsTheForeground()
    {
        Assert.True(White.Hover.Luminance < White.Luminance);
        Assert.True(Black.Hover.Luminance > Black.Luminance);
        Assert.True(White.Pressed.Luminance < White.Hover.Luminance);
    }

    [Theory]
    [InlineData("#1e90ff", 30, 144, 255)]
    [InlineData("#1E90FF", 30, 144, 255)]
    [InlineData("#fff", 255, 255, 255)]
    [InlineData("  #000  ", 0, 0, 0)]
    [InlineData("rgb(30, 144, 255)", 30, 144, 255)]
    [InlineData("rgb(30 144 255)", 30, 144, 255)]
    [InlineData("rgba(30, 144, 255, 0.5)", 30, 144, 255)]
    [InlineData("rgb(30 144 255 / 80%)", 30, 144, 255)]
    public void ACssColourIsRead(string css, byte r, byte g, byte b) =>
        Assert.Equal(new CaptionColour(r, g, b), CaptionColour.Parse(css));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("red")]
    [InlineData("#12")]
    [InlineData("#gggggg")]
    [InlineData("rgb(300, 0, 0)")]
    [InlineData("rgba(0, 0, 0, 0)")]
    [InlineData("transparent")]
    public void WhatIsNotAnOpaqueColourIsRefused(string? css) => Assert.Null(CaptionColour.Parse(css));
}

[Trait("Category", "unit")]
public sealed class CaptionPageTests
{
    [Fact]
    public void TheThemeColourComesFirst() =>
        Assert.Equal(new CaptionColour(30, 144, 255),
            CaptionPage.Read("{\"theme\":\"#1e90ff\",\"body\":\"rgb(255, 255, 255)\",\"html\":\"rgba(0, 0, 0, 0)\"}"));

    [Fact]
    public void WithoutAThemeColourTheBodyBackgroundFollows() =>
        Assert.Equal(new CaptionColour(255, 255, 255),
            CaptionPage.Read("{\"theme\":\"\",\"body\":\"rgb(255, 255, 255)\",\"html\":\"rgb(0, 0, 0)\"}"));

    [Fact]
    public void ATransparentBodyLeavesTheRootsBackground() =>
        Assert.Equal(new CaptionColour(10, 20, 30),
            CaptionPage.Read("{\"theme\":\"\",\"body\":\"rgba(0, 0, 0, 0)\",\"html\":\"rgb(10, 20, 30)\"}"));

    [Fact]
    public void AnUnreadableThemeColourFallsBackToTheBackground() =>
        Assert.Equal(new CaptionColour(1, 2, 3),
            CaptionPage.Read("{\"theme\":\"teal\",\"body\":\"rgb(1, 2, 3)\",\"html\":\"\"}"));

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("not json")]
    [InlineData("{\"theme\":\"\",\"body\":\"rgba(0, 0, 0, 0)\",\"html\":\"rgba(0, 0, 0, 0)\"}")]
    public void ANoColourPageGivesNone(string? result) => Assert.Null(CaptionPage.Read(result));
}
