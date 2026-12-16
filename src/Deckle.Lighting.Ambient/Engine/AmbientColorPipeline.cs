using Deckle.Composition;

namespace Deckle.Lighting.Ambient;

internal static class AmbientColorPipeline
{
    public static bool IsBlackSource((float R, float G, float B) linear)
        => linear.R == 0f && linear.G == 0f && linear.B == 0f;

    public static SrgbColor ApplyTuning(
        SrgbColor color,
        bool isBlack,
        double saturationBoost,
        double brightnessCurveX1,
        double brightnessCurveY1,
        double brightnessCurveX2,
        double brightnessCurveY2,
        bool minBrightnessEnabled,
        int minBrightness)
    {
        if (isBlack)
        {
            return minBrightnessEnabled
                ? ApplyMinBrightness(SrgbColor.Black, minBrightness)
                : SrgbColor.Black;
        }

        SrgbColor saturated = ApplySaturationBoost(color, saturationBoost);
        SrgbColor shaped = AmbientBrightnessCurve.Apply(
            saturated,
            brightnessCurveX1,
            brightnessCurveY1,
            brightnessCurveX2,
            brightnessCurveY2);
        return minBrightnessEnabled
            ? ApplyMinBrightness(shaped, minBrightness)
            : shaped;
    }

    private static SrgbColor ApplySaturationBoost(SrgbColor color, double boost)
    {
        if (Math.Abs(boost - 1.0) < 0.001) return color;

        var (rLin, gLin, bLin) = color.ToLinear();
        var (L, C, h) = ColorSpace.LinearRgbToOklch(rLin, gLin, bLin);
        if (C <= 0f) return color;

        float newC = (float)Math.Max(0.0, C * boost);
        return SrgbColor.FromLinear(ColorSpace.OklchToLinearRgb(L, newC, h));
    }

    internal static SrgbColor ApplyMinBrightness(SrgbColor color, int minBri)
    {
        int floorByte = Math.Clamp(minBri, 0, 254);
        if (floorByte == 0) return color;

        float floor = floorByte / 255f;
        float max = color.Max;
        if (max <= 0f) return new SrgbColor(floor, floor, floor);
        if (max >= floor) return color;

        return color.Scale(floor / max);
    }
}
