using Deckle.Hosting.SelfCheck;
using Xunit;

namespace Deckle.Hosting.Tests;

// The system's capture of the self-check's off-screen window came back white
// save the caption buttons on 28 November. These pin what is told void and what
// is not, on synthetic pixels.
public class CaptureFlatnessTests
{
    private const int Width = 2400;
    private const int Height = 1800;

    private static byte[] Frame(int width, int height, byte r, byte g, byte b)
    {
        var bgra = new byte[width * height * 4];
        for (int i = 0; i < bgra.Length; i += 4)
        {
            bgra[i] = b;
            bgra[i + 1] = g;
            bgra[i + 2] = r;
            bgra[i + 3] = 255;
        }
        return bgra;
    }

    private static void Set(byte[] bgra, int width, int x, int y, byte r, byte g, byte b)
    {
        int i = (y * width + x) * 4;
        bgra[i] = b;
        bgra[i + 1] = g;
        bgra[i + 2] = r;
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Measure_TellsVoidAWhiteFrameWithASmallBlockWhereTheCaptionButtonsAre()
    {
        byte[] frame = Frame(Width, Height, 255, 255, 255);
        // About 356 pixels at the top right, as the caption buttons were.
        for (int y = 20; y < 24; y++)
            for (int x = Width - 110; x < Width - 21; x++)
                Set(frame, Width, x, y, 0x80, 0x80, 0x80);

        CaptureFlatness.Result flat = CaptureFlatness.Measure(frame, Width, Height);

        Assert.True(flat.IsVoid);
        Assert.Equal("#FFFFFF", flat.Hex);
        Assert.True(flat.Share >= CaptureFlatness.VoidShare);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Measure_DoesNotTellVoidAFrameHalfOneColourHalfAnother()
    {
        byte[] frame = Frame(Width, Height, 255, 255, 255);
        for (int y = 0; y < Height; y++)
            for (int x = Width / 2; x < Width; x++)
                Set(frame, Width, x, y, 0x2B, 0x7A, 0x78);

        CaptureFlatness.Result flat = CaptureFlatness.Measure(frame, Width, Height);

        Assert.False(flat.IsVoid);
        Assert.InRange(flat.Share, 0.49, 0.51);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Measure_DoesNotTellVoidAFrameWithOnePercentOfScatteredOtherPixels()
    {
        byte[] frame = Frame(Width, Height, 255, 255, 255);
        // Every hundredth pixel of the interior is another colour.
        for (int n = 0; n < Width * Height; n += 100)
        {
            int x = n % Width, y = n / Width;
            if (x >= 30 && x < Width - 30 && y >= 30 && y < Height - 30)
                Set(frame, Width, x, y, 0, 0, 0);
        }

        CaptureFlatness.Result flat = CaptureFlatness.Measure(frame, Width, Height);

        Assert.False(flat.IsVoid);
        Assert.InRange(flat.Share, 0.98, 0.992);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Measure_LeavesTheBorderOut()
    {
        byte[] frame = Frame(200, 100, 10, 20, 30);
        // A ring of another colour in the border (4 pixels at this size).
        for (int x = 0; x < 200; x++)
            for (int y = 0; y < 4; y++)
                Set(frame, 200, x, y, 255, 0, 0);

        CaptureFlatness.Result flat = CaptureFlatness.Measure(frame, 200, 100);

        Assert.Equal(1.0, flat.Share);
        Assert.Equal("#0A141E", flat.Hex);
    }
}
