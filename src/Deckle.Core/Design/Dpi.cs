namespace Deckle.Core;

public static class Dpi
{
    public const uint ReferenceDpi = 96;

    public static double ScaleOf(uint dpi) => dpi / (double)ReferenceDpi;

    public static int ToPixels(int dip, double dpiScale)
        => (int)Math.Round(dip * dpiScale, MidpointRounding.AwayFromZero);
}
