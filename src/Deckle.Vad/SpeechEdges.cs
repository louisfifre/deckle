using System;
using System.Collections.Generic;

namespace Deckle.Vad;

public static class SpeechEdges
{
    public const int MinSpeechMs = 50;

    public static SileroVadOptions OptionsFor(SileroVadOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options with { MinSpeechDurationMs = Math.Min(options.MinSpeechDurationMs, MinSpeechMs) };
    }

    public static float[] Slice(float[] samples, IReadOnlyList<SpeechSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(segments);

        if (segments.Count == 0) return Array.Empty<float>();
        return samples[segments[0].StartSample..segments[^1].EndSample];
    }
}
