namespace Deckle.Audio.Internal;

internal static class MonoConverter
{
    public static void ToMono(ReadOnlySpan<float> interleaved, int channels, int frames, Span<float> mono)
    {
        if (channels <= 0) throw new ArgumentOutOfRangeException(nameof(channels));
        if (interleaved.Length < frames * channels)
            throw new ArgumentException("The source holds fewer frames than asked.", nameof(interleaved));
        if (mono.Length < frames)
            throw new ArgumentException("The destination is shorter than the frames to convert.", nameof(mono));

        if (channels == 1)
        {
            for (int f = 0; f < frames; f++)
                mono[f] = Finite(interleaved[f]);
            return;
        }

        float inverseChannels = 1f / channels;
        for (int f = 0; f < frames; f++)
        {
            ReadOnlySpan<float> frame = interleaved.Slice(f * channels, channels);
            float sum = 0f;
            for (int c = 0; c < channels; c++)
                sum += Finite(frame[c]);
            mono[f] = sum * inverseChannels;
        }
    }

    private static float Finite(float sample) => float.IsFinite(sample) ? sample : 0f;
}
