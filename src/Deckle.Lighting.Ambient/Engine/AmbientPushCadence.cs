namespace Deckle.Lighting.Ambient;

internal static class AmbientPushCadence
{
    private const int SmoothingReferenceRateHz = 15;

    private const int DefaultRateHz = SmoothingReferenceRateHz;

    public static int ResolveRateHz(int? preferredTransportRateHz)
        => preferredTransportRateHz is > 0
            ? preferredTransportRateHz.Value
            : DefaultRateHz;

    public static double AdaptSmoothingAlpha(double referenceAlpha, int actualRateHz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actualRateHz);
        return AdaptSmoothingAlpha(referenceAlpha, 1.0 / actualRateHz);
    }

    public static double AdaptSmoothingAlpha(double referenceAlpha, double dtSeconds)
    {
        if (double.IsNaN(referenceAlpha))
            return 1.0;

        double clampedAlpha = Math.Clamp(referenceAlpha, 0.0, 1.0);
        if (clampedAlpha is 0.0 or 1.0)
            return clampedAlpha;
        if (!(dtSeconds > 0.0))
            return 0.0;

        return 1.0 - Math.Pow(
            1.0 - clampedAlpha,
            dtSeconds * SmoothingReferenceRateHz);
    }

    public static long AdvanceDeadline(
        long previousDeadline,
        long tickStartedAt,
        long tickCompletedAt,
        long intervalTicks,
        out long skippedSlots)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(intervalTicks);

        skippedSlots = Math.Max(0, (tickStartedAt - previousDeadline) / intervalTicks);

        long nextDeadline = tickStartedAt + intervalTicks;
        if (tickCompletedAt >= nextDeadline)
        {
            long intervalsMissedDuringTick =
                ((tickCompletedAt - nextDeadline) / intervalTicks) + 1;
            skippedSlots += intervalsMissedDuringTick;
            nextDeadline += intervalsMissedDuringTick * intervalTicks;
        }

        return nextDeadline;
    }
}
