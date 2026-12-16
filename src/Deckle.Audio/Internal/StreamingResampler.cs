namespace Deckle.Audio.Internal;

internal sealed class StreamingResampler
{
    private const int ZeroCrossings = 16;

    private const double KaiserBeta = 8.0;

    private const double CutoffShare = 0.9;

    private readonly bool _passthrough;
    private readonly int _up;
    private readonly int _down;
    private readonly int _halfWidth;
    private readonly double[][] _phases;
    private readonly long _flushPadding;

    private float[] _history = new float[1024];
    private int _historyCount;
    private long _historyStart;
    private long _inputTotal;
    private long _nextOutput;

    private float[] _output = new float[512];

    public StreamingResampler(int inputRate, int outputRate)
    {
        if (inputRate <= 0) throw new ArgumentOutOfRangeException(nameof(inputRate));
        if (outputRate <= 0) throw new ArgumentOutOfRangeException(nameof(outputRate));

        InputRate = inputRate;
        OutputRate = outputRate;

        if (inputRate == outputRate)
        {
            _passthrough = true;
            _phases = [];
            return;
        }

        int gcd = Gcd(inputRate, outputRate);
        _up = outputRate / gcd;
        _down = inputRate / gcd;

        double cutoff = CutoffShare * 0.5 * Math.Min(inputRate, outputRate) / inputRate;
        _halfWidth = (int)Math.Ceiling(ZeroCrossings / (2.0 * cutoff));
        _flushPadding = _halfWidth;

        _phases = new double[_up][];
        for (int phase = 0; phase < _up; phase++)
            _phases[phase] = BuildKernel(phase, cutoff);
    }

    public int InputRate { get; }
    public int OutputRate { get; }

    public int LookAheadSamples => _passthrough ? 0 : _halfWidth;

    public ReadOnlySpan<float> Process(ReadOnlySpan<float> input)
    {
        if (_passthrough)
        {
            _inputTotal += input.Length;
            return input;
        }

        Append(input);
        _inputTotal += input.Length;
        return Produce(finalising: false);
    }

    public ReadOnlySpan<float> Flush()
    {
        if (_passthrough) return ReadOnlySpan<float>.Empty;

        Append(new float[_flushPadding]);
        return Produce(finalising: true);
    }

    private ReadOnlySpan<float> Produce(bool finalising)
    {
        long inputEnd = _historyStart + _historyCount;
        int written = 0;

        while (true)
        {
            long position = _nextOutput * _down;
            long centre = position / _up;
            int phase = (int)(position % _up);

            if (finalising)
            {
                if (position >= _inputTotal * _up) break;
            }
            else if (centre + _halfWidth >= inputEnd)
            {
                break;
            }

            if (written == _output.Length)
                Array.Resize(ref _output, _output.Length * 2);
            _output[written++] = (float)Convolve(_phases[phase], centre);
            _nextOutput++;
        }

        Trim();
        return _output.AsSpan(0, written);
    }

    private double Convolve(double[] kernel, long centre)
    {
        long first = centre - _halfWidth + 1;
        double sum = 0;
        for (int i = 0; i < kernel.Length; i++)
        {
            long index = first + i - _historyStart;
            if (index < 0 || index >= _historyCount) continue;
            sum += kernel[i] * _history[index];
        }
        return sum;
    }

    private void Append(ReadOnlySpan<float> input)
    {
        int required = _historyCount + input.Length;
        if (required > _history.Length)
            Array.Resize(ref _history, Math.Max(required, _history.Length * 2));
        input.CopyTo(_history.AsSpan(_historyCount));
        _historyCount = required;
    }

    private void Trim()
    {
        long keepFrom = _nextOutput * _down / _up - _halfWidth + 1;
        int drop = (int)Math.Clamp(keepFrom - _historyStart, 0, _historyCount);
        if (drop == 0) return;

        Array.Copy(_history, drop, _history, 0, _historyCount - drop);
        _historyCount -= drop;
        _historyStart += drop;
    }

    private double[] BuildKernel(int phase, double cutoff)
    {
        double fraction = (double)phase / _up;
        var taps = new double[2 * _halfWidth];
        double sum = 0;
        for (int i = 0; i < taps.Length; i++)
        {
            double offset = (i - _halfWidth + 1) - fraction;
            double window = Kaiser(offset / _halfWidth);
            double tap = 2.0 * cutoff * Sinc(2.0 * cutoff * offset) * window;
            taps[i] = tap;
            sum += tap;
        }
        for (int i = 0; i < taps.Length; i++)
            taps[i] /= sum;
        return taps;
    }

    private static double Sinc(double x)
        => Math.Abs(x) < 1e-12 ? 1.0 : Math.Sin(Math.PI * x) / (Math.PI * x);

    private static double Kaiser(double x)
    {
        if (Math.Abs(x) >= 1.0) return 0.0;
        return BesselI0(KaiserBeta * Math.Sqrt(1.0 - x * x)) / BesselI0(KaiserBeta);
    }

    private static double BesselI0(double x)
    {
        double sum = 1.0;
        double term = 1.0;
        double quarterSquare = x * x / 4.0;
        for (int k = 1; k < 60; k++)
        {
            term *= quarterSquare / ((double)k * k);
            sum += term;
            if (term < sum * 1e-17) break;
        }
        return sum;
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return a;
    }
}
