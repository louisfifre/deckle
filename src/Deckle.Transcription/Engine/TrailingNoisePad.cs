namespace Deckle.Transcription;

internal static class TrailingNoisePad
{
    internal const int SampleRate = 16_000;
    internal const int PadMs = 500;
    internal const int PadSamples = SampleRate / 1000 * PadMs;
    internal const double TargetRmsDbfs = -60.0;

    private const int Seed = 0x5EED;

    private static readonly float Amplitude =
        (float)(Math.Pow(10.0, TargetRmsDbfs / 20.0) * Math.Sqrt(3.0));

    internal static float[] Append(ReadOnlySpan<float> samples)
    {
        var padded = new float[samples.Length + PadSamples];
        samples.CopyTo(padded);

        var random = new Random(Seed);
        for (int i = samples.Length; i < padded.Length; i++)
            padded[i] = (float)(random.NextDouble() * 2.0 - 1.0) * Amplitude;

        return padded;
    }
}
