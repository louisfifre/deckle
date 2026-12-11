namespace Deckle.Transcription;

public sealed class EnergySegmenterSettings
{
    public int    HangoverMaxMs       { get; set; } = 5_000;
    public int    HangoverMinMs       { get; set; } = 1_000;
    public int    HangoverRampStartMs { get; set; } = 15_000;
    public int    HangoverRampEndMs   { get; set; } = 120_000;
    public double HangoverCurveX1     { get; set; } = 0.85;
    public double HangoverCurveY1     { get; set; } = 0.10;
    public double HangoverCurveX2     { get; set; } = 0.90;
    public double HangoverCurveY2     { get; set; } = 0.25;
    public int    MarginMs            { get; set; } = 150;
}
