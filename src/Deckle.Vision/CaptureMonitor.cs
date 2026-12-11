namespace Deckle.Vision;

public sealed record CaptureMonitor(
    string DeviceName,
    bool IsPrimary,
    int Width,
    int Height);
