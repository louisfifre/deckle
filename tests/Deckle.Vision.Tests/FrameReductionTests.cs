using System.Reflection;
using Deckle.Composition;
using Windows.UI;
using Xunit;

namespace Deckle.Vision.Tests;

[Trait("Category", "integration")]
public sealed class FrameReductionTests
{
    [Fact]
    public void TheShaderBytecodeIsEmbedded()
    {
        using var stream = typeof(FrameSampler).Assembly
            .GetManifestResourceStream("Deckle.Vision.FrameReduce.cso");

        Assert.NotNull(stream);
        var magic = new byte[4];
        Assert.Equal(4, stream.Read(magic, 0, 4));
        Assert.Equal("DXBC", System.Text.Encoding.ASCII.GetString(magic));
    }

    [Fact]
    public async Task TheShaderMatchesAnExactBoxMeanOnAnEvenSize()
    {
        const int width = 3840, height = 2112;
        byte[] pixels = SdrDesktop(width, height);
        using var rig = new WarpRig();
        nint texture = rig.CreateTexture(width, height, hdr: false, pixels);

        var sample = await Sample(rig, width, height, hdr: false, texture, FrameSamplerPath.GpuReduction);

        Assert.Equal((60, 33), (sample.Cols, sample.Rows));
        int worst = WorstSdrDifference(sample, ExpectedSdrGrid(pixels, width, height, sample.Cols, sample.Rows));
        Assert.True(worst <= 1, $"worst channel difference {worst} levels");
    }

    [Fact]
    public async Task TheShaderMatchesTheMipChainOnAnEvenSize()
    {
        const int width = 3840, height = 2112;
        using var rig = new WarpRig();
        nint texture = rig.CreateTexture(width, height, hdr: false, SdrDesktop(width, height));

        var legacy = await Sample(rig, width, height, hdr: false, texture, FrameSamplerPath.Legacy);
        var reduced = await Sample(rig, width, height, hdr: false, texture, FrameSamplerPath.GpuReduction);

        int worst = WorstSdrDifference(reduced, legacy.Grid);
        Assert.True(worst <= 2, $"worst channel difference {worst} levels");
    }

    [Fact]
    public async Task TheShaderMatchesTheMipChainOnA4KDesktop()
    {
        const int width = 3840, height = 2160;
        using var rig = new WarpRig();
        nint texture = rig.CreateTexture(width, height, hdr: false, SdrDesktop(width, height, withBlock: false));

        var legacy = await Sample(rig, width, height, hdr: false, texture, FrameSamplerPath.Legacy);
        var reduced = await Sample(rig, width, height, hdr: false, texture, FrameSamplerPath.GpuReduction);

        Assert.Equal((legacy.Cols, legacy.Rows), (reduced.Cols, reduced.Rows));
        int worst = WorstSdrDifference(reduced, legacy.Grid);
        Assert.True(worst <= 8, $"worst channel difference {worst} levels");
    }

    [Fact]
    public async Task TheShaderKeepsTheLinearAverageOfTheMipChain()
    {
        const int width = 3840, height = 2160;
        using var rig = new WarpRig();
        nint texture = rig.CreateTexture(width, height, hdr: false, SdrDesktop(width, height, withBlock: false));

        var legacy = await Sample(rig, width, height, hdr: false, texture, FrameSamplerPath.Legacy);
        var reduced = await Sample(rig, width, height, hdr: false, texture, FrameSamplerPath.GpuReduction);

        AssertClose(legacy.AverageLinear.R, reduced.AverageLinear.R, 0.08f);
        AssertClose(legacy.AverageLinear.G, reduced.AverageLinear.G, 0.08f);
        AssertClose(legacy.AverageLinear.B, reduced.AverageLinear.B, 0.08f);
    }

    [Fact]
    public async Task TheShaderMatchesTheMipChainOnAnHdrDesktop()
    {
        const int width = 1920, height = 1056;
        using var rig = new WarpRig();
        nint texture = rig.CreateTexture(width, height, hdr: true, HdrDesktop(width, height));

        var legacy = await Sample(rig, width, height, hdr: true, texture, FrameSamplerPath.Legacy);
        var reduced = await Sample(rig, width, height, hdr: true, texture, FrameSamplerPath.GpuReduction);

        Assert.Equal((60, 33), (reduced.Cols, reduced.Rows));
        int worst = WorstSdrDifference(reduced, legacy.Grid);
        Assert.True(worst <= 2, $"worst channel difference {worst} levels");
        AssertClose(legacy.AverageLinear.R, reduced.AverageLinear.R, 0.02f);
    }

    [Fact]
    public async Task ABlackFrameStaysExactlyBlack()
    {
        const int width = 1920, height = 1056;
        using var rig = new WarpRig();
        nint texture = rig.CreateTexture(width, height, hdr: false, new byte[width * height * 4]);

        var sample = await Sample(rig, width, height, hdr: false, texture, FrameSamplerPath.GpuReduction);

        Assert.Equal((0f, 0f, 0f), sample.AverageLinear);
    }

    [Fact]
    public async Task TheShaderPathIsTheDefaultAndCanBeForcedBackToLegacy()
    {
        using var rig = new WarpRig();
        await using var forced = rig.CreateSampler(1920, 1056, hdr: false, FrameSamplerPath.Legacy);
        await using var normal = rig.CreateSampler(1920, 1056, hdr: false, FrameSamplerPath.GpuReduction);

        Assert.Equal(FrameSamplerPath.Legacy, forced.ActivePath);
        Assert.Equal(FrameSamplerPath.GpuReduction, normal.ActivePath);
    }

    [Fact]
    public async Task TheFirstFrameIsPublishedWithoutAnotherFrame()
    {
        const int width = 1920, height = 1056;
        using var rig = new WarpRig();
        nint red = rig.CreateTexture(width, height, hdr: false, Uniform(width, height, b: 0, g: 0, r: 255));
        await using var sampler = rig.CreateSampler(width, height, hdr: false, FrameSamplerPath.GpuReduction);

        Assert.True(sampler.Process(new CapturedFrame(red, width, height, 1)));

        Assert.Equal(Color.FromArgb(255, 255, 0, 0), sampler.LatestSample!.Grid[0]);
    }

    [Fact]
    public async Task TheLastFrameBeforeTheScreenGoesStillIsNotStrandedInTheRing()
    {
        const int width = 1920, height = 1056;
        using var rig = new WarpRig();
        nint red = rig.CreateTexture(width, height, hdr: false, Uniform(width, height, b: 0, g: 0, r: 255));
        nint blue = rig.CreateTexture(width, height, hdr: false, Uniform(width, height, b: 255, g: 0, r: 0));
        await using var sampler = rig.CreateSampler(width, height, hdr: false, FrameSamplerPath.GpuReduction);

        for (int i = 0; i < 6; i++)
            Assert.True(sampler.Process(new CapturedFrame(red, width, height, 1 + i)));
        Assert.True(sampler.Process(new CapturedFrame(blue, width, height, 100)));

        var deadline = DateTime.UtcNow.AddSeconds(5);
        Color last;
        do
        {
            sampler.CompletePending();
            last = sampler.LatestSample!.Grid[0];
            if (last == Color.FromArgb(255, 0, 0, 255)) break;
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
        while (DateTime.UtcNow < deadline);

        Assert.Equal(Color.FromArgb(255, 0, 0, 255), last);
    }

    [Fact]
    public async Task AFrameNeverGoesBackToAnOlderOne()
    {
        const int width = 1920, height = 1056;
        using var rig = new WarpRig();
        nint[] shades = Enumerable.Range(0, 8)
            .Select(i => rig.CreateTexture(width, height, hdr: false,
                Uniform(width, height, b: 0, g: (byte)(30 * (i + 1)), r: 0)))
            .ToArray();
        await using var sampler = rig.CreateSampler(width, height, hdr: false, FrameSamplerPath.GpuReduction);

        int previous = -1;
        for (int i = 0; i < shades.Length; i++)
        {
            Assert.True(sampler.Process(new CapturedFrame(shades[i], width, height, 1 + i)));
            int green = sampler.LatestSample!.Grid[0].G;
            Assert.True(green >= previous, $"frame {i} published green {green} after {previous}");
            previous = green;
        }
    }

    private static byte[] Uniform(int width, int height, byte b, byte g, byte r)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = b;
            pixels[i + 1] = g;
            pixels[i + 2] = r;
            pixels[i + 3] = 255;
        }
        return pixels;
    }

    private static byte[] SdrDesktop(int width, int height, bool withBlock = true)
    {
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 4;
                byte b = (byte)(x * 255L / (width - 1));
                byte g = (byte)(y * 255L / (height - 1));
                byte r = (byte)(255 - (x + y) * 255L / (width + height - 2));
                bool block = withBlock && x >= width / 4 && x < width / 2 && y >= height / 3 && y < height * 2 / 3;
                pixels[i + 0] = block ? (byte)240 : b;
                pixels[i + 1] = block ? (byte)200 : g;
                pixels[i + 2] = block ? (byte)30 : r;
                pixels[i + 3] = 255;
            }
        }
        return pixels;
    }

    private static byte[] HdrDesktop(int width, int height)
    {
        var pixels = new byte[width * height * 8];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 8;
                Write(pixels, i + 0, 3f * x / (width - 1));
                Write(pixels, i + 2, 3f * y / (height - 1));
                Write(pixels, i + 4, 1.5f * (x + y) / (width + height - 2));
                Write(pixels, i + 6, 1f);
            }
        }
        return pixels;

        static void Write(byte[] buffer, int offset, float value)
            => BitConverter.TryWriteBytes(buffer.AsSpan(offset, 2), (Half)value);
    }

    private static async Task<SampledFrame> Sample(
        WarpRig rig, int width, int height, bool hdr, nint texture, FrameSamplerPath path)
    {
        await using var sampler = rig.CreateSampler(width, height, hdr, path);
        Assert.Equal(path, sampler.ActivePath);

        var frame = new CapturedFrame(texture, width, height, timestampTicks: 1);
        Assert.True(sampler.Process(frame));
        return sampler.LatestSample ?? throw new Xunit.Sdk.XunitException("no sample was published");
    }

    private static void AssertClose(float expected, float actual, float relativeTolerance)
        => Assert.True(
            Math.Abs(actual - expected) <= expected * relativeTolerance,
            $"expected {expected} within {relativeTolerance:P0}, got {actual}");

    private static int WorstSdrDifference(SampledFrame actual, Color[] expected)
    {
        Assert.Equal(expected.Length, actual.Grid.Length);
        int worst = 0;
        for (int i = 0; i < expected.Length; i++)
        {
            worst = Math.Max(worst, Math.Abs(actual.Grid[i].R - expected[i].R));
            worst = Math.Max(worst, Math.Abs(actual.Grid[i].G - expected[i].G));
            worst = Math.Max(worst, Math.Abs(actual.Grid[i].B - expected[i].B));
        }
        return worst;
    }

    private static Color[] ExpectedSdrGrid(byte[] pixels, int width, int height, int cols, int rows)
    {
        var grid = new Color[cols * rows];
        for (int cy = 0; cy < rows; cy++)
        {
            for (int cx = 0; cx < cols; cx++)
            {
                int x0 = cx * width / cols, x1 = (cx + 1) * width / cols;
                int y0 = cy * height / rows, y1 = (cy + 1) * height / rows;
                long sumB = 0, sumG = 0, sumR = 0;
                for (int y = y0; y < y1; y++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        int i = (y * width + x) * 4;
                        sumB += pixels[i];
                        sumG += pixels[i + 1];
                        sumR += pixels[i + 2];
                    }
                }
                double n = (x1 - x0) * (double)(y1 - y0);
                grid[cy * cols + cx] = Color.FromArgb(
                    255,
                    (byte)Math.Round(sumR / n),
                    (byte)Math.Round(sumG / n),
                    (byte)Math.Round(sumB / n));
            }
        }
        return grid;
    }
}
