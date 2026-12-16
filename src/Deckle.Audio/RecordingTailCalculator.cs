using Deckle.Audio;

namespace Deckle.Audio;

public static class RecordingTailCalculator
{
    public readonly record struct TailDiagnostic(
        double TailRms,
        double TailDbfs,
        int    TailMs,
        bool   TailActive,
        string TailState);

    public static TailDiagnostic? ComputeTail(System.Collections.Generic.IReadOnlyList<float> rmsLog)
    {
        int n = rmsLog.Count;
        if (n == 0) return null;

        int tailCount = System.Math.Min(12, n);
        double tailSumSq = 0;
        for (int i = n - tailCount; i < n; i++)
        {
            double v = rmsLog[i];
            tailSumSq += v * v;
        }
        double tailRms = System.Math.Sqrt(tailSumSq / tailCount);
        double tailDbfs = PcmConversion.ToDbfs((float)tailRms);
        int tailMs = tailCount * 50;
        bool tailActive = tailDbfs > -50;
        string tailState = tailActive ? "active" : "silent";
        return new TailDiagnostic(tailRms, tailDbfs, tailMs, tailActive, tailState);
    }
}