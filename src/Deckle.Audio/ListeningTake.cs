using System;

namespace Deckle.Audio;

public sealed class ListeningTake
{
    public ListeningTake(float[] raw)
    {
        Raw = raw ?? throw new ArgumentNullException(nameof(raw));
    }

    public float[] Raw { get; }

    public float[] Render(double strength, PreprocessingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        strength = Math.Clamp(strength, 0.0, 1.0);
        if (strength == 0.0 || Raw.Length == 0) return (float[])Raw.Clone();

        float[] processed = TranscriptionPreprocessor.Process(Raw, settings).Pcm;
        if (strength == 1.0) return processed;

        float wet = (float)strength;
        var output = new float[Raw.Length];
        for (int i = 0; i < output.Length; i++)
        {
            output[i] = Raw[i] + (processed[i] - Raw[i]) * wet;
        }
        return output;
    }
}
