using System;

namespace Deckle.Audio;

public static class TranscriptionPreprocessor
{
    public const double SampleRate = 16000.0;

    public static PreprocessingResult Process(float[] pcm, PreprocessingSettings s)
    {
        if (pcm.Length == 0)
        {
            return new PreprocessingResult(pcm, -120.0, -120.0, 0.0, 0f);
        }

        double inputRmsDbfs = RmsDbfs(pcm);

        float[] buf = (float[])pcm.Clone();

        if (s.HighPassEnabled)
        {
            new HighPassFilter(s.HighPassHz, SampleRate).ProcessInPlace(buf);
        }

        if (s.GateEnabled)
        {
            new NoiseGate(s.GateThresholdDbfs, s.GateRatio, s.GateAttackMs, s.GateReleaseMs, SampleRate)
                .ProcessInPlace(buf);
        }

        if (s.CompressorEnabled)
        {
            new Compressor(s.CompThresholdDbfs, s.CompRatio, s.CompKneeDb, s.CompAttackMs, s.CompReleaseMs, SampleRate)
                .ProcessInPlace(buf);
        }

        double makeupDb = 0.0;
        double measuredDb = RmsDbfs(buf);
        if (measuredDb > -120.0)
        {
            makeupDb = Math.Clamp(s.TargetRmsDbfs - measuredDb, -s.MaxMakeupGainDb, s.MaxMakeupGainDb);
            if (makeupDb != 0.0)
            {
                float g = (float)Math.Pow(10.0, makeupDb / 20.0);
                for (int i = 0; i < buf.Length; i++) buf[i] *= g;
            }
        }

        if (s.LimiterEnabled)
        {
            new Limiter(s.LimiterCeilingDbfs, s.LimiterReleaseMs, SampleRate).ProcessInPlace(buf);
        }

        double outputRmsDbfs = RmsDbfs(buf);
        float outputPeak = Peak(buf);

        return new PreprocessingResult(buf, inputRmsDbfs, outputRmsDbfs, makeupDb, outputPeak);
    }

    internal static double RmsDbfs(ReadOnlySpan<float> x)
    {
        if (x.Length == 0) return -120.0;
        double sumSq = 0.0;
        for (int i = 0; i < x.Length; i++)
        {
            double v = x[i];
            sumSq += v * v;
        }
        double rms = Math.Sqrt(sumSq / x.Length);
        return rms > 0.0 ? 20.0 * Math.Log10(rms) : -120.0;
    }

    private static float Peak(ReadOnlySpan<float> x)
    {
        float peak = 0f;
        for (int i = 0; i < x.Length; i++)
        {
            float a = Math.Abs(x[i]);
            if (a > peak) peak = a;
        }
        return peak;
    }
}

public readonly record struct PreprocessingResult(
    float[] Pcm,
    double InputRmsDbfs,
    double OutputRmsDbfs,
    double MakeupGainDb,
    float OutputPeak);
