using System;

namespace Deckle.Audio;

internal sealed class HighPassFilter
{
    private readonly float _b0, _b1, _b2, _a1, _a2;
    private float _z1, _z2;

    public HighPassFilter(double cutoffHz, double sampleRate, double q = 0.70710678118)
    {
        double w0    = 2.0 * Math.PI * cutoffHz / sampleRate;
        double cosW0 = Math.Cos(w0);
        double sinW0 = Math.Sin(w0);
        double alpha = sinW0 / (2.0 * q);

        double a0 = 1.0 + alpha;
        _b0 = (float)(((1.0 + cosW0) / 2.0) / a0);
        _b1 = (float)((-(1.0 + cosW0)) / a0);
        _b2 = (float)(((1.0 + cosW0) / 2.0) / a0);
        _a1 = (float)((-2.0 * cosW0) / a0);
        _a2 = (float)((1.0 - alpha) / a0);
    }

    public void ProcessInPlace(float[] x)
    {
        float b0 = _b0, b1 = _b1, b2 = _b2, a1 = _a1, a2 = _a2;
        float z1 = _z1, z2 = _z2;
        for (int i = 0; i < x.Length; i++)
        {
            float xn = x[i];
            float yn = b0 * xn + z1;
            z1 = b1 * xn - a1 * yn + z2;
            z2 = b2 * xn - a2 * yn;
            x[i] = yn;
        }
        _z1 = z1;
        _z2 = z2;
    }
}
