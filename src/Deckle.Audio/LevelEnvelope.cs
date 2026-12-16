namespace Deckle.Audio;

internal static class LevelEnvelope
{
    // The capture's usual device packet, the step of the live bar.
    public const int WindowSamples = (int)(TranscriptionPreprocessor.SampleRate / 100);

    public const double WindowSeconds = WindowSamples / TranscriptionPreprocessor.SampleRate;

    public static double[] Of(ReadOnlySpan<float> samples)
    {
        var levels = new double[(samples.Length + WindowSamples - 1) / WindowSamples];
        double? bar = null;
        for (int i = 0; i < levels.Length; i++)
        {
            int start = i * WindowSamples;
            var window = samples.Slice(start, Math.Min(WindowSamples, samples.Length - start));
            var level = CaptureLevel.Of(window, (int)TranscriptionPreprocessor.SampleRate);
            bar = VoiceLevelMeterScale.Ballistic(bar, VoiceLevelMeterScale.RmsToDbfs(level.Rms), level.DurationMs);
            levels[i] = bar.Value;
        }
        return levels;
    }

    public static int IndexAt(double elapsedSeconds) => (int)(elapsedSeconds / WindowSeconds);
}
