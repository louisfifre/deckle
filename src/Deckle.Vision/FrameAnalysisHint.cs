namespace Deckle.Vision;

public readonly record struct FrameAnalysisHint
{
    public double? MeanLuma { get; init; }

    public (double X, double Y)? PeakPosition { get; init; }

    public double? DayNightEstimate { get; init; }
}
