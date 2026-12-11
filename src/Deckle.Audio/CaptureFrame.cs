namespace Deckle.Audio;

public readonly record struct CaptureFrame(
    System.ReadOnlyMemory<float> Samples,
    float Rms);
