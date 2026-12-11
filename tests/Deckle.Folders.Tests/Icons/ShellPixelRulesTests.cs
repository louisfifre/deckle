using Xunit;

namespace Deckle.Folders.Tests;

[Trait("Category", "unit")]
public sealed class ShellPixelRulesTests
{
    [Theory]
    [InlineData(FileAttributes.Normal, true)]
    [InlineData(FileAttributes.Archive | FileAttributes.ReadOnly, true)]
    [InlineData(FileAttributes.Archive | (FileAttributes)0x80000, true)]
    [InlineData(FileAttributes.Offline, false)]
    [InlineData((FileAttributes)0x40000, false)]
    [InlineData(FileAttributes.Archive | (FileAttributes)0x400000, false)]
    public void OnlyAFileWhoseContentIsOnTheDiskIsLocal(FileAttributes attributes, bool local)
    {
        Assert.Equal(local, FileContentPresence.IsLocal(attributes));
    }

    [Fact]
    public void ABitmapWithoutAlphaIsMadeOpaque()
    {
        byte[] pixels = [10, 20, 30, 0, 0, 0, 0, 0];
        ShellImagePixels.OpaqueIfNoAlpha(pixels);
        Assert.Equal([10, 20, 30, 255, 0, 0, 0, 255], pixels);
    }

    [Fact]
    public void ABitmapWithAlphaPassesUntouched()
    {
        byte[] pixels = [10, 20, 30, 128, 0, 0, 0, 0];
        ShellImagePixels.OpaqueIfNoAlpha(pixels);
        Assert.Equal([10, 20, 30, 128, 0, 0, 0, 0], pixels);
    }

    [Fact]
    public void AnEmptyBitmapStaysTransparent()
    {
        byte[] pixels = new byte[8];
        ShellImagePixels.OpaqueIfNoAlpha(pixels);
        Assert.All(pixels, b => Assert.Equal(0, b));
    }
}
