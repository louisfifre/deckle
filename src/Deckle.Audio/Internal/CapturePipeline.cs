namespace Deckle.Audio.Internal;

internal sealed class CapturePipeline
{
    public const int OutputRate = SubWindowAssembler.SampleRate;

    private readonly CaptureFormat _format;
    private readonly StreamingResampler _resampler;
    private readonly SubWindowAssembler _windows = new();
    private readonly FloatTakeBuffer _take;
    private readonly List<float> _rmsLog;
    private readonly Action<float>? _audioLevel;
    private readonly Action<CaptureFrame>? _frame;
    private readonly Action<CaptureLevel>? _level;
    private readonly LowAudioTracker? _lowAudio;
    private readonly Action? _onLowAudio;
    private readonly SubWindowAssembler.WindowHandler _onWindow;

    private float[] _mono = new float[1024];

    public CapturePipeline(
        CaptureFormat format,
        bool retainAudio,
        List<float> rmsLog,
        Action<float>? audioLevel,
        Action<CaptureFrame>? frame,
        Action<CaptureLevel>? level,
        LowAudioTracker? lowAudio,
        Action? onLowAudio)
    {
        _format = format;
        _resampler = new StreamingResampler(format.SampleRate, OutputRate);
        _take = new FloatTakeBuffer(initialCapacity: OutputRate, retain: retainAudio);
        _rmsLog = rmsLog;
        _audioLevel = audioLevel;
        _frame = frame;
        _level = level;
        _lowAudio = lowAudio;
        _onLowAudio = onLowAudio;
        _onWindow = OnWindow;
    }

    public long SampleCount => _take.Count;

    public double Seconds => _take.Count / (double)OutputRate;

    public float[] ToArray() => _take.ToArray();

    public void Accept(ReadOnlySpan<float> interleaved, int frames)
    {
        if (frames <= 0) return;

        if (_mono.Length < frames) _mono = new float[Math.Max(frames, _mono.Length * 2)];
        Span<float> mono = _mono.AsSpan(0, frames);
        MonoConverter.ToMono(interleaved, _format.Channels, frames, mono);

        Emit(_resampler.Process(mono));
    }

    public void Finish() => Emit(_resampler.Flush());

    private void Emit(ReadOnlySpan<float> samples)
    {
        if (samples.IsEmpty) return;

        _take.Append(samples);
        _level?.Invoke(CaptureLevel.Of(samples, OutputRate));
        _windows.Push(samples, _onWindow);
    }

    private void OnWindow(ReadOnlySpan<float> window, float rms)
    {
        _rmsLog.Add(rms);
        _audioLevel?.Invoke(rms);
        _frame?.Invoke(new CaptureFrame(window.ToArray(), rms));

        if (_lowAudio is not null && _lowAudio.Observe(rms, SubWindowAssembler.WindowMs))
            _onLowAudio?.Invoke();
    }
}
