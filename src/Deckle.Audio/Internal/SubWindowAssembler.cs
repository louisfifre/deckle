namespace Deckle.Audio.Internal;

internal sealed class SubWindowAssembler
{
    public const int SampleRate = 16000;
    public const int WindowMs = 50;
    public const int WindowSamples = SampleRate * WindowMs / 1000;

    public delegate void WindowHandler(ReadOnlySpan<float> window, float rms);

    private readonly float[] _pending = new float[WindowSamples];
    private int _pendingCount;

    public void Push(ReadOnlySpan<float> samples, WindowHandler onWindow)
    {
        while (!samples.IsEmpty)
        {
            if (_pendingCount == 0 && samples.Length >= WindowSamples)
            {
                Emit(samples[..WindowSamples], onWindow);
                samples = samples[WindowSamples..];
                continue;
            }

            int take = Math.Min(WindowSamples - _pendingCount, samples.Length);
            samples[..take].CopyTo(_pending.AsSpan(_pendingCount));
            _pendingCount += take;
            samples = samples[take..];

            if (_pendingCount == WindowSamples)
            {
                Emit(_pending, onWindow);
                _pendingCount = 0;
            }
        }
    }

    private static void Emit(ReadOnlySpan<float> window, WindowHandler onWindow)
    {
        double sumSquares = 0;
        foreach (float sample in window)
            sumSquares += (double)sample * sample;
        float rms = (float)Math.Min(1.0, Math.Sqrt(sumSquares / window.Length));
        onWindow(window, rms);
    }
}
