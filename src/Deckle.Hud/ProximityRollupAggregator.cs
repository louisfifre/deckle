namespace Deckle.Hud;

internal sealed class ProximityRollupAggregator
{
    internal const int Capacity = 2048;

    private readonly int[] _distances = new int[Capacity];
    private int _writeIdx;
    private int _totalSamples;
    private byte _minAlpha;
    private byte _maxAlpha;

    public ProximityRollupAggregator() { Reset(); }

    public int TotalSamples => _totalSamples;
    public byte MinAlpha => _minAlpha;
    public byte MaxAlpha => _maxAlpha;

    public void Reset()
    {
        _writeIdx = 0;
        _totalSamples = 0;
        _minAlpha = 255;
        _maxAlpha = 0;
    }

    public void Add(int distanceDip, byte alpha)
    {
        _distances[_writeIdx] = distanceDip;
        _writeIdx = (_writeIdx + 1) % Capacity;
        _totalSamples++;
        if (alpha < _minAlpha) _minAlpha = alpha;
        if (alpha > _maxAlpha) _maxAlpha = alpha;
    }

    public (int P50, int P95) ComputePercentiles()
    {
        if (_totalSamples == 0)
            throw new InvalidOperationException("ComputePercentiles requires at least one sample.");

        int count = Math.Min(_totalSamples, Capacity);
        var snap = new int[count];
        Array.Copy(_distances, snap, count);
        Array.Sort(snap);
        int p50 = snap[count / 2];
        int p95Idx = (int)Math.Min(count - 1, Math.Floor(count * 0.95));
        return (p50, snap[p95Idx]);
    }
}
