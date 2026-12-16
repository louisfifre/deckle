namespace Deckle.Lighting;

public sealed record HueLightState(
    bool On,
    byte Brightness,
    string? ColorMode,
    double[]? Xy,
    int? ColorTemperature,
    int? Hue,
    byte? Saturation)
{
    private const int    BrightnessTolerance  = 2;
    private const double XyTolerance          = 0.002;
    private const int    MiredTolerance       = 2;
    private const int    HueTolerance         = 200;
    private const int    SaturationTolerance  = 2;

    public bool Matches(HueLightState actual)
    {
        ArgumentNullException.ThrowIfNull(actual);
        if (On != actual.On) return false;
        if (!On) return true;
        if (Math.Abs(Brightness - actual.Brightness) > BrightnessTolerance) return false;

        return ColorMode switch
        {
            "xy" when Xy is [var x, var y] =>
                actual.Xy is [var ax, var ay]
                && Math.Abs(x - ax) <= XyTolerance
                && Math.Abs(y - ay) <= XyTolerance,
            "ct" when ColorTemperature is { } ct =>
                actual.ColorTemperature is { } act && Math.Abs(ct - act) <= MiredTolerance,
            "hs" when Hue is { } hue && Saturation is { } sat =>
                actual.Hue is { } ah && actual.Saturation is { } asat
                && Math.Abs(hue - ah) <= HueTolerance
                && Math.Abs(sat - asat) <= SaturationTolerance,
            _ => true,
        };
    }
}
