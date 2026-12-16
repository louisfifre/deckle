using System;

namespace Deckle.Audio;

internal sealed class Compressor
{
    private readonly double _thresholdDb;
    private readonly double _ratio;
    private readonly double _kneeDb;
    private readonly double _attackCoef;
    private readonly double _releaseCoef;

    private double _gainReductionDb;

    public Compressor(
        double thresholdDbfs,
        double ratio,
        double kneeDb,
        double attackMs,
        double releaseMs,
        double sampleRate)
    {
        _thresholdDb = thresholdDbfs;
        _ratio       = Math.Max(1.0, ratio);
        _kneeDb      = Math.Max(0.0, kneeDb);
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
            double levelDb = a > 1e-9 ? 8.685889638065035 * Math.Log(a) : -180.0;

            double target = ComputeGainReductionDb(levelDb);

            double coef = target < _gainReductionDb ? _attackCoef : _releaseCoef;
            _gainReductionDb = coef * _gainReductionDb + (1.0 - coef) * target;

            float gain = (float)Math.Exp(_gainReductionDb * 0.11512925464970229);
            x[i] *= gain;
        }
    }

    private double ComputeGainReductionDb(double levelDb)
    {
        double over = levelDb - _thresholdDb;
        double outDb;

        if (2.0 * over <= -_kneeDb)
        {
            outDb = levelDb;
        }
        else if (2.0 * Math.Abs(over) <= _kneeDb)
        {
            double t = over + _kneeDb / 2.0;
            outDb = levelDb + (1.0 / _ratio - 1.0) * t * t / (2.0 * _kneeDb);
        }
        else
        {
            outDb = _thresholdDb + over / _ratio;
        }

        return outDb - levelDb;
    }
}
