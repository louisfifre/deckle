using Windows.UI;

namespace Deckle.Composition;

public static class ColorSpace
{
    public static Color OklchToRgb(float L, float C, float hTurns)
    {
        var (rLin, gLin, bLin) = OklchToLinearRgb(L, C, hTurns);

        return Color.FromArgb(
            0xFF,
            (byte)MathF.Round(Math.Clamp(LinearToSrgb(rLin), 0f, 1f) * 255f),
            (byte)MathF.Round(Math.Clamp(LinearToSrgb(gLin), 0f, 1f) * 255f),
            (byte)MathF.Round(Math.Clamp(LinearToSrgb(bLin), 0f, 1f) * 255f));
    }

    public static Color OklchToRgbInGamut(float L, float C, float hTurns)
    {
        var (rLin, gLin, bLin) = OklchToLinearRgbInGamut(L, C, hTurns);

        return Color.FromArgb(
            0xFF,
            (byte)MathF.Round(LinearToSrgb(rLin) * 255f),
            (byte)MathF.Round(LinearToSrgb(gLin) * 255f),
            (byte)MathF.Round(LinearToSrgb(bLin) * 255f));
    }

    public static (float R, float G, float B) OklchToLinearRgbInGamut(float L, float C, float hTurns)
    {
        float lightness = Math.Clamp(L, 0f, 1f);
        float ceiling = MathF.Max(0f, C);
        var rgb = OklchToLinearRgb(lightness, ceiling, hTurns);
        if (!IsInSrgbGamut(rgb))
        {
            float inside = 0f, outside = ceiling;
            for (int i = 0; i < 16; i++)
            {
                float middle = (inside + outside) / 2f;
                if (IsInSrgbGamut(OklchToLinearRgb(lightness, middle, hTurns))) inside = middle;
                else outside = middle;
            }
            rgb = OklchToLinearRgb(lightness, inside, hTurns);
        }
        return (Math.Clamp(rgb.R, 0f, 1f), Math.Clamp(rgb.G, 0f, 1f), Math.Clamp(rgb.B, 0f, 1f));
    }

    private const float GamutTolerance = 1e-5f;

    private static bool IsInSrgbGamut((float R, float G, float B) c)
        => c.R >= -GamutTolerance && c.R <= 1f + GamutTolerance
        && c.G >= -GamutTolerance && c.G <= 1f + GamutTolerance
        && c.B >= -GamutTolerance && c.B <= 1f + GamutTolerance;

    public static (float L, float C, float h) RgbToOklch(byte r, byte g, byte b)
        => LinearRgbToOklch(SrgbToLinear8Lut[r], SrgbToLinear8Lut[g], SrgbToLinear8Lut[b]);

    public static float LinearToSrgb(float x)
    {
        if (x < 0f) return -LinearToSrgb(-x);
        return x <= 0.0031308f
            ? 12.92f * x
            : 1.055f * MathF.Pow(x, 1f / 2.4f) - 0.055f;
    }

    public static float SrgbToLinear(float x)
    {
        if (x < 0f) return -SrgbToLinear(-x);
        return x <= 0.04045f
            ? x / 12.92f
            : MathF.Pow((x + 0.055f) / 1.055f, 2.4f);
    }

    public static readonly float[] SrgbToLinear8Lut = InitSrgbToLinear8Lut();

    private static float[] InitSrgbToLinear8Lut()
    {
        var lut = new float[256];
        for (int i = 0; i < 256; i++)
            lut[i] = SrgbToLinear(i / 255f);
        return lut;
    }

    public static Color ScRgbToSrgb(float r, float g, float b, float contentPeak, double exposureEv = 0.0)
    {
        float gain = MathF.Pow(2f, (float)exposureEv);
        float rE = r * gain;
        float gE = g * gain;
        float bE = b * gain;

        float W = MathF.Max(contentPeak, 1f);
        float invHableW = 1f / Hable(W);

        float rN = Hable(rE) * invHableW;
        float gN = Hable(gE) * invHableW;
        float bN = Hable(bE) * invHableW;

        return Color.FromArgb(
            0xFF,
            (byte)MathF.Round(LinearToSrgb(Math.Clamp(rN, 0f, 1f)) * 255f),
            (byte)MathF.Round(LinearToSrgb(Math.Clamp(gN, 0f, 1f)) * 255f),
            (byte)MathF.Round(LinearToSrgb(Math.Clamp(bN, 0f, 1f)) * 255f));
    }

    public static float Hable(float x)
    {
        const float A = 0.15f, B = 0.50f, C = 0.10f, D = 0.20f, E = 0.02f, F = 0.30f;
        return ((x * (A * x + C * B) + D * E) / (x * (A * x + B) + D * F)) - E / F;
    }

    public static (float L, float C, float h) LinearRgbToOklch(float rLin, float gLin, float bLin)
    {
        float lLin = 0.4122214708f * rLin + 0.5363325363f * gLin + 0.0514459929f * bLin;
        float mLin = 0.2119034982f * rLin + 0.6806995451f * gLin + 0.1073969566f * bLin;
        float sLin = 0.0883024619f * rLin + 0.2817188376f * gLin + 0.6299787005f * bLin;

        float l_ = MathF.Cbrt(lLin);
        float m_ = MathF.Cbrt(mLin);
        float s_ = MathF.Cbrt(sLin);

        float L    = 0.2104542553f * l_ + 0.7936177850f * m_ - 0.0040720468f * s_;
        float a    = 1.9779984951f * l_ - 2.4285922050f * m_ + 0.4505937099f * s_;
        float bLab = 0.0259040371f * l_ + 0.7827717662f * m_ - 0.8086757660f * s_;

        float C = MathF.Sqrt(a * a + bLab * bLab);
        float hRad = MathF.Atan2(bLab, a);
        float h = hRad / MathF.Tau;
        if (h < 0f) h += 1f;

        return (L, C, h);
    }

    public static (float R, float G, float B) OklchToLinearRgb(float L, float C, float hTurns)
    {
        float hRad = hTurns * MathF.Tau;
        float a    = C * MathF.Cos(hRad);
        float b    = C * MathF.Sin(hRad);

        float l_ = L + 0.3963377774f * a + 0.2158037573f * b;
        float m_ = L - 0.1055613458f * a - 0.0638541728f * b;
        float s_ = L - 0.0894841775f * a - 1.2914855480f * b;

        float lc = l_ * l_ * l_;
        float mc = m_ * m_ * m_;
        float sc = s_ * s_ * s_;

        float rLin = +4.0767416621f * lc - 3.3077115913f * mc + 0.2309699292f * sc;
        float gLin = -1.2684380046f * lc + 2.6097574011f * mc - 0.3413193965f * sc;
        float bLin = -0.0041960863f * lc - 0.7034186147f * mc + 1.7076147010f * sc;

        return (rLin, gLin, bLin);
    }
}
