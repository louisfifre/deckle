namespace Deckle.Transcription.Parakeet;

internal static class LongAudioChunker
{
    public const int SampleRate = 16_000;

    public const int MaxChunkSamples = 120 * SampleRate;

    public const int SearchSamples = 10 * SampleRate;

    public const int QuietRegionSamples = SampleRate / 5;

    private const int StepSamples = SampleRate / 50;

    public static IReadOnlyList<AudioChunk> Split(ReadOnlySpan<float> samples)
    {
        var chunks = new List<AudioChunk>();
        int position = 0;
        while (samples.Length - position > MaxChunkSamples)
        {
            int cut = FindCut(samples, position);
            chunks.Add(new AudioChunk(position, cut - position));
            position = cut;
        }

        if (position < samples.Length)
            chunks.Add(new AudioChunk(position, samples.Length - position));
        return chunks;
    }

    private static int FindCut(ReadOnlySpan<float> samples, int chunkStart)
    {
        int limit = chunkStart + MaxChunkSamples;
        int searchStart = limit - SearchSamples;

        int windowLength = limit - searchStart;
        var prefix = new double[windowLength + 1];
        for (int i = 0; i < windowLength; i++)
        {
            double s = samples[searchStart + i];
            prefix[i + 1] = prefix[i] + s * s;
        }

        double bestEnergy = double.MaxValue;
        int bestStart = windowLength - QuietRegionSamples;
        for (int start = 0; start + QuietRegionSamples <= windowLength; start += StepSamples)
        {
            double energy = prefix[start + QuietRegionSamples] - prefix[start];
            if (energy <= bestEnergy)
            {
                bestEnergy = energy;
                bestStart = start;
            }
        }

        return searchStart + bestStart + QuietRegionSamples / 2;
    }
}
