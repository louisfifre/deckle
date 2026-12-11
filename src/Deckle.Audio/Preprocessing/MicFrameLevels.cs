using System;

namespace Deckle.Audio;

internal static class MicFrameLevels
{
    public const int FrameSamples = 800;

    public const double Percentile = 0.9;

    private const double SilenceFloorDbfs = -120.0;

    public static MicFrameLevelReading Measure(ReadOnlySpan<float> pcm, double voiceLevelDbfs)
    {
        if (pcm.IsEmpty)
            return new MicFrameLevelReading(SilenceFloorDbfs, 0.0, 0);

        int frames = Math.Max(1, pcm.Length / FrameSamples);
        var levels = new double[frames];
        var detector = new VoiceDetector(voiceLevelDbfs);
        int voiced = 0;
        for (int f = 0; f < frames; f++)
        {
            ReadOnlySpan<float> frame = frames == 1 && pcm.Length < FrameSamples
                ? pcm
                : pcm.Slice(f * FrameSamples, FrameSamples);
            float rms = Rms(frame);
            levels[f] = rms <= 0f ? SilenceFloorDbfs : 20.0 * Math.Log10(rms);
            if (detector.Push(rms)) voiced++;
        }

        Array.Sort(levels);
        int rank = (int)Math.Ceiling(Percentile * frames) - 1;
        double loudestTenth = levels[Math.Clamp(rank, 0, frames - 1)];

        return new MicFrameLevelReading(loudestTenth, (double)voiced / frames, frames);
    }

    private static float Rms(ReadOnlySpan<float> frame)
    {
        double sum = 0.0;
        foreach (float s in frame) sum += (double)s * s;
        return (float)Math.Sqrt(sum / frame.Length);
    }
}

internal readonly record struct MicFrameLevelReading(
    double LoudestTenthDbfs,
    double VoicedShare,
    int Frames);
