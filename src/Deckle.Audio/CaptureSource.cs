namespace Deckle.Audio;

public enum CaptureMode
{
    Raw,

    Default,
}

public readonly record struct CaptureSource(
    string DeviceName,
    CaptureMode Mode,
    bool Exclusive,
    int SampleRate,
    int Channels,
    double InputLatencyMs);
