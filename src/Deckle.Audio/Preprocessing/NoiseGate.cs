using System;

namespace Deckle.Audio;

internal sealed class NoiseGate
{
    private readonly double _thresholdDb;
    private readonly double _ratio;
    private readonly double _attackCoef;
    private readonly double _releaseCoef;

    private double _gainReductionDb;

    public NoiseGate(
        double thresholdDbfs,
        double ratio,
        double attackMs,
        double releaseMs,
        double sampleRate)
    {
        _thresholdDb = thresholdDbfs;
        _ratio       = Math.Max(1.0, ratio);
        _attackCoef  = TimeConstant(attackMs, sampleRate);
        _releaseCoef = TimeConstant(releaseMs, sampleRate);
    }

    private static double TimeConstant(double ms, double sampleRate)
    {
        if (ms <= 0.0) return 0.0;
        return Math.Exp(-1.0 / (ms * 0.001 * sampleRate));
    }

    public void ProcessInPlace(float[] x)
    {
        for (int i = 0; i < x.Length; i++)
        {
            double a = Math.Abs(x[i]);
            double levelDb = a > 1e-9 ? 20.0 * Math.Log10(a) : -180.0;

            double under = _thresholdDb - levelDb;
            double target = under > 0.0 ? -under * (_ratio - 1.0) : 0.0;

            double coef = target < _gainReductionDb ? _releaseCoef : _attackCoef;
            _gainReductionDb = coef * _gainReductionDb + (1.0 - coef) * target;

            float gain = (float)Math.Pow(10.0, _gainReductionDb / 20.0);
            x[i] *= gain;
        }
    }
}
