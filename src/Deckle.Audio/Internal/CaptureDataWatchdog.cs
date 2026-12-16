namespace Deckle.Audio;

internal struct CaptureDataWatchdog
{
    public const int ThresholdMs = 1000;

    private long _lastDataMs;
    private bool _stalled;
    private bool _opened;
    private bool _open;

    public int Stalls { get; private set; }
    public long LongestGapMs { get; private set; }
    public bool Recovered { get; private set; }

    public readonly long MsSinceData(long elapsedMs) => elapsedMs - _lastDataMs;

    public CaptureAnomalyTransition ObserveData(long elapsedMs)
    {
        TrackGap(elapsedMs);
        _lastDataMs = elapsedMs;
        _stalled = false;

        if (!_open) return CaptureAnomalyTransition.None;
        _open = false;
        Recovered = true;
        return CaptureAnomalyTransition.Recovered;
    }

    public CaptureAnomalyTransition ObserveIdle(long elapsedMs)
    {
        if (_stalled || MsSinceData(elapsedMs) < ThresholdMs)
            return CaptureAnomalyTransition.None;

        _stalled = true;
        Stalls++;
        if (_opened) return CaptureAnomalyTransition.None;

        _opened = true;
        _open = true;
        return CaptureAnomalyTransition.Opened;
    }

    public void Close(long elapsedMs)
    {
        if (_stalled) TrackGap(elapsedMs);
    }

    private void TrackGap(long elapsedMs)
    {
        long gap = MsSinceData(elapsedMs);
        if (gap > LongestGapMs) LongestGapMs = gap;
    }
}
