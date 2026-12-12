using Deckle.Lighting;
using Xunit;

namespace Deckle.Lighting.Tests;

// LightColor carries 16 bits per channel and keeps a byte face for what
// counts in bytes (the REST path, the preview swatches, the logs).
[Trait("Category", "unit")]
public sealed class LightColorTests
{
    // What the Hue Entertainment stream received before the colours had 16
    // bits: each byte repeated in both halves.
    [Fact]
    public void AColourBuiltFromBytesFillsTheSixteenBits()
    {
        var color = new LightColor(0xAB, 0x00, 0xFF);

        Assert.Equal(0xABAB, color.R16);
        Assert.Equal(0x0000, color.G16);
        Assert.Equal(0xFFFF, color.B16);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(128, 0)]
    [InlineData(129, 1)]
    [InlineData(0xABAB, 0xAB)]
    [InlineData(0xFFFF, 0xFF)]
    public void TheByteFaceReadsTheNearestByte(int deep, int expectedByte)
    {
        var color = LightColor.From16Bit((ushort)deep, 0, 0);

        Assert.Equal((byte)expectedByte, color.R);
    }

    [Fact]
    public void TwoColoursOneSixteenBitUnitApartAreDifferentColours()
    {
        var color = new LightColor(10, 10, 10);
        var oneUnitBrighter = LightColor.From16Bit((ushort)(color.R16 + 1), color.G16, color.B16);

        Assert.NotEqual(color, oneUnitBrighter);
        Assert.Equal(color.R, oneUnitBrighter.R);
    }
}
