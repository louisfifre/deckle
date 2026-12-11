using System;

namespace Deckle.Catalog;

public sealed record PauseScale(double SpeechEnd, double Span, double TickStep)
{
    private const double MinBurst = 0.5;
    private const int TargetTicks = 5;
    private const double Headroom = 1.05;

    public static PauseScale For(double minimumSpeech, double margin, double cutAfter)
    {
        double burst = Math.Max(MinBurst, 2 * Clean(minimumSpeech));
        double pause = Math.Max(Clean(cutAfter), Clean(margin));
        double raw = (burst + pause) * Headroom;
        double step = AxisTicks.NiceStep(raw, TargetTicks);
        double span = step > 0 ? Math.Ceiling(raw / step - 1e-9) * step : raw;
        return new PauseScale(burst, MagnitudeGrain.Snap(span, 6), step);
    }

    public double Fraction(double seconds) => Span <= 0 ? 0 : Math.Clamp(seconds / Span, 0, 1);

    public double Seconds(double fraction) => fraction * Span;

    public bool IsBlip(double minimumSpeech) => minimumSpeech > SpeechEnd;

    private static double Clean(double v) => double.IsNaN(v) || double.IsInfinity(v) || v < 0 ? 0 : v;
}
