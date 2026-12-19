namespace Deckle.Input;

internal sealed class RepeatingIncident(int threshold, double quietMs)
{
    private int _streak;
    private double _lastOccurrenceMs = double.NegativeInfinity;

    public bool IsOpen { get; private set; }

    public int Occurrences => _streak;

    public bool Record(double nowMs, int occurrences = 1)
    {
        if (occurrences <= 0) return false;

        _streak += occurrences;
        _lastOccurrenceMs = nowMs;
        if (IsOpen || _streak < threshold) return false;

        IsOpen = true;
        return true;
    }

    public bool Clear(double nowMs, out int total)
    {
        total = 0;
        if (!IsOpen)
        {
            _streak = 0;
            return false;
        }

        if (nowMs - _lastOccurrenceMs < quietMs) return false;

        total = _streak;
        _streak = 0;
        IsOpen = false;
        return true;
    }

    public bool Close(out int total)
    {
        total = IsOpen ? _streak : 0;
        bool wasOpen = IsOpen;
        _streak = 0;
        IsOpen = false;
        return wasOpen;
    }
}
