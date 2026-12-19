using System;

namespace Deckle.Audio;

internal sealed class Limiter
{
    private readonly float _ceiling;
    private readonly double _releaseCoef;
    private float _gain = 1f;

    public Limiter(double ceilingDbfs, double releaseMs, double sampleRate)
    {
        _ceiling     = (float)Math.Pow(10.0, ceilingDbfs / 20.0);
        _releaseCoef = releaseMs <= 0.0 ? 0.0 : Math.Exp(-1.0 / (releaseMs * 0.001 * sampleRate));
    }

    public void ProcessInPlace(float[] x)
    {
        float ceiling = _ceiling;
        double releaseCoef = _releaseCoef;
        float gain = _gain;

        for (int i = 0; i < x.Length; i++)
        {
            float a = Math.Abs(x[i]);

            float target = a > 1e-12f ? Math.Min(1f, ceiling / a) : 1f;

            if (target < gain)
            {
                gain = target;
            }
            else
            {
                gain = (float)(releaseCoef * gain + (1.0 - releaseCoef) * target);
            }

            x[i] *= gain;
        }

        _gain = gain;
    }
}
