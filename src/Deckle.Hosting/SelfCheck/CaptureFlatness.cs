namespace Deckle.Hosting.SelfCheck;

// How much of a capture is one colour, so a capture that cannot be true is told
// from one that is. Pure: a test hands it pixels.
//
// The system's capture of the self-check's off-screen window came back white
// save the caption buttons on 28 November, with no error, and the report
// counted it as passed. No real window is one colour over 99.9 % of its
// interior, so a capture that flat is a value that cannot be true: the run is
// void, neither passed nor failed.
public static class CaptureFlatness
{
    // The share of the interior one colour covers, from which a capture is void.
    public const double VoidShare = 0.999;

    public readonly record struct Result(byte Red, byte Green, byte Blue, double Share)
    {
        public string Hex => $"#{Red:X2}{Green:X2}{Blue:X2}";

        public bool IsVoid => Share >= VoidShare;
    }

    // The width of the border left out of the measure: the caption buttons the
    // system draws and the window's own edge are not the window's content.
    public static int Border(int width, int height) => Math.Max(4, Math.Min(width, height) / 100);

    // The dominant colour of the interior (alpha ignored) and the share of the
    // interior it covers. An interior with no pixel gives share 0: nothing was
    // seen flat there.
    public static Result Measure(ReadOnlySpan<byte> bgra, int width, int height)
    {
        if (width <= 0 || height <= 0 || bgra.Length < (long)width * height * 4)
            throw new ArgumentException("The pixels do not fill width x height in BGRA8.");

        int border = Border(width, height);
        int interiorWidth = width - 2 * border;
        int interiorHeight = height - 2 * border;
        if (interiorWidth <= 0 || interiorHeight <= 0) return new Result(0, 0, 0, 0);

        var counts = new Dictionary<int, int>();
        // A flat run is the usual case: the colour just counted is kept apart,
        // so the dictionary is touched when the colour changes.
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
