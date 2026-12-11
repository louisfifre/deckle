namespace Deckle.Hosting.SelfCheck;

public static class CaptureFlatness
{
    public const double VoidShare = 0.999;

    public readonly record struct Result(byte Red, byte Green, byte Blue, double Share)
    {
        public string Hex => $"#{Red:X2}{Green:X2}{Blue:X2}";

        public bool IsVoid => Share >= VoidShare;
    }

    public static int Border(int width, int height) => Math.Max(4, Math.Min(width, height) / 100);

    public static Result Measure(ReadOnlySpan<byte> bgra, int width, int height)
    {
        if (width <= 0 || height <= 0 || bgra.Length < (long)width * height * 4)
            throw new ArgumentException("The pixels do not fill width x height in BGRA8.");

        int border = Border(width, height);
        int interiorWidth = width - 2 * border;
        int interiorHeight = height - 2 * border;
        if (interiorWidth <= 0 || interiorHeight <= 0) return new Result(0, 0, 0, 0);

        var counts = new Dictionary<int, int>();
        int last = -1;
        int run = 0;
        for (int y = border; y < height - border; y++)
        {
            int row = (y * width + border) * 4;
            for (int x = 0; x < interiorWidth; x++)
            {
                int i = row + x * 4;
                int rgb = (bgra[i + 2] << 16) | (bgra[i + 1] << 8) | bgra[i];
                if (rgb == last)
                {
                    run++;
                    continue;
                }
                if (last >= 0) counts[last] = counts.GetValueOrDefault(last) + run;
                last = rgb;
                run = 1;
            }
        }
        if (last >= 0) counts[last] = counts.GetValueOrDefault(last) + run;

        int dominant = 0, most = 0;
        foreach ((int rgb, int count) in counts)
        {
            if (count > most)
            {
                dominant = rgb;
                most = count;
            }
        }
        double share = (double)most / ((long)interiorWidth * interiorHeight);
        return new Result((byte)((dominant >> 16) & 0xFF), (byte)((dominant >> 8) & 0xFF), (byte)(dominant & 0xFF), share);
    }
}
