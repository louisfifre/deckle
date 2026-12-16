namespace Deckle.Vision;

internal sealed class CapturePacer
{
    private readonly long _intervalTicks;
    private readonly long _toleranceTicks;
    private long _nextDueTicks;
    private bool _started;

    public CapturePacer(int targetFrameRateHz, long ticksPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetFrameRateHz);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerSecond);
        _intervalTicks = ticksPerSecond / targetFrameRateHz;
        _toleranceTicks = _intervalTicks / 8;
    }

    public bool TryAdmit(long nowTicks)
    {
        if (!_started)
        {
            _started = true;
            _nextDueTicks = nowTicks + _intervalTicks;
            return true;
        }

        if (nowTicks < _nextDueTicks - _toleranceTicks)
        {
            return false;
        }

        _nextDueTicks += _intervalTicks;
        if (_nextDueTicks <= nowTicks)
        {
            _nextDueTicks = nowTicks + _intervalTicks;
        }
        return true;
    }
}
