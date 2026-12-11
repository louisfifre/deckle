namespace Deckle.Audio;

public readonly record struct CaptureLevel(float Rms, float Peak, double DurationMs)
{
    public static CaptureLevel Of(ReadOnlySpan<float> samples, int sampleRate)
    {
        if (samples.IsEmpty) return new CaptureLevel(0f, 0f, 0);

        double sumSquares = 0;
        float peak = 0f;
        foreach (float sample in samples)
        {
            sumSquares += (double)sample * sample;
            float magnitude = Math.Abs(sample);
            if (magnitude > peak) peak = magnitude;
        }

        float rms = (float)Math.Min(1.0, Math.Sqrt(sumSquares / samples.Length));
        return new CaptureLevel(rms, Math.Min(1f, peak), samples.Length * 1000.0 / sampleRate);
    }
}
