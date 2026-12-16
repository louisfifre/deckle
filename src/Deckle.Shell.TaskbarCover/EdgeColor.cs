namespace Deckle.Shell.TaskbarCover;

public static class EdgeColor
{
    public static uint Dominant(ReadOnlySpan<uint> pixels) => Dominant(pixels, out _);

    public static uint Dominant(ReadOnlySpan<uint> pixels, out double share)
    {
        share = 0;
        if (pixels.IsEmpty) return 0;

        Span<int> counts = stackalloc int[4096];
        counts.Clear();
        foreach (uint p in pixels) counts[Bucket(p)]++;

        int best = 0;
        for (int i = 1; i < counts.Length; i++)
            if (counts[i] > counts[best]) best = i;

        long r = 0, g = 0, b = 0;
        foreach (uint p in pixels)
        {
            if (Bucket(p) != best) continue;
            r += (p >> 16) & 0xFF;
            g += (p >> 8) & 0xFF;
            b += p & 0xFF;
        }
        int n = counts[best];
        share = (double)n / pixels.Length;
        return (uint)(r / n) | (uint)(g / n) << 8 | (uint)(b / n) << 16;
    }

    public const double PlainShare = 0.9;

    private static int Bucket(uint p)
        => (int)(((p >> 20) & 0xF) << 8 | ((p >> 12) & 0xF) << 4 | ((p >> 4) & 0xF));
}
