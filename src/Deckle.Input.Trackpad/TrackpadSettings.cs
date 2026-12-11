namespace Deckle.Input.Trackpad;

public sealed class TrackpadSettings
{
    public bool Enabled { get; set; } = false;

    public double DragSpeed { get; set; } = 1.0;

    public double PressDelayMs { get; set; } = 50;

    public const double MinPressDelayMs = 0;
    public const double MaxPressDelayMs = 100;

    public double PressDistancePx { get; set; } = 5;

    public const double MinPressDistancePx = 0;
    public const double MaxPressDistancePx = 24;
}
