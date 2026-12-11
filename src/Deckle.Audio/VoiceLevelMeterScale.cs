namespace Deckle.Audio;

internal static class VoiceLevelMeterScale
{
    public const double MinDbfs = -80.0;
    public const double MaxDbfs = -10.0;

    public const double SliderStepDb = 1.0;

    public const double SilenceFloorDbfs = -120.0;

    public const double PeakHoldSeconds = 1.0;

    public const double LoudestWindowSeconds = 3.0;

    public static double RmsToDbfs(float rms)
        => rms <= 0f ? SilenceFloorDbfs : 20.0 * Math.Log10(rms);

    public static double Fraction(double dbfs)
    {
        if (double.IsNaN(dbfs)) return 0.0;
        return Math.Clamp((dbfs - MinDbfs) / (MaxDbfs - MinDbfs), 0.0, 1.0);
    }

    public const double AttackMs = 5.0;
    public const double ReleaseMs = 300.0;

    public static double Ballistic(double? previousDbfs, double sampleDbfs, double elapsedMs)
    {
        if (previousDbfs is not { } previous) return sampleDbfs;
        if (elapsedMs <= 0) return previous;
        double tau = sampleDbfs > previous ? AttackMs : ReleaseMs;
        double keep = Math.Exp(-elapsedMs / tau);
        return previous * keep + sampleDbfs * (1.0 - keep);
    }

    public static (double PeakDbfs, double HeldSinceSeconds) NextPeak(
        double peakDbfs, double heldSinceSeconds, double valueDbfs, double nowSeconds)
    {
        if (valueDbfs >= peakDbfs) return (valueDbfs, nowSeconds);
        if (nowSeconds - heldSinceSeconds >= PeakHoldSeconds) return (valueDbfs, heldSinceSeconds);
        return (peakDbfs, heldSinceSeconds);
    }
}
