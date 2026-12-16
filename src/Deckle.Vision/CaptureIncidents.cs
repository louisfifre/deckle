namespace Deckle.Vision;

public static class CaptureIncidentKinds
{
    public const string AcquireFailures = "acquire_failures";

    public const string Recreate = "recreate";

    public const string AccessLoss = "access_loss";
}

public static class CaptureLossCauses
{
    public const string AccessLost = "access_lost";

    public const string SecureDesktop = "secure_desktop";
}

internal sealed class CaptureIncidents
{
    internal const int AccessLossThreshold = 4;
    internal const int AccessLossWindowMs = 30_000;

    internal const int AccessQuietMs = 10_000;

    private readonly int _acquireThreshold;
    private readonly long _ticksPerSecond;

    private int _acquireFailures;
    private long _acquireStartTicks;
    private bool _acquireOpen;

    private int _lossCount;
    private long _lossWindowStartTicks;
    private long _lastLossTicks;
    private bool _lossOpen;

    private int _recreateAttempts;
    private long _recreateStartTicks;
    private bool _recreateStarted;
    private bool _recreateOpen;

    internal CaptureIncidents(int acquireFailureThreshold, long ticksPerSecond)
    {
        _acquireThreshold = acquireFailureThreshold;
        _ticksPerSecond = ticksPerSecond;
    }

    internal void AcquireFailed(int hr, long nowTicks)
    {
        if (_acquireFailures == 0) _acquireStartTicks = nowTicks;
        _acquireFailures++;
        if (!_acquireOpen && _acquireFailures >= _acquireThreshold)
        {
            _acquireOpen = true;
            DeckleVisionSource.Log.AcquireFrameIncident(hr, _acquireFailures);
        }
    }

    internal void AcquireReadable(long nowTicks)
    {
        if (_acquireFailures == 0) return;
        if (_acquireOpen)
        {
            DeckleVisionSource.Log.AcquireFrameRecovered(
                _acquireFailures, ElapsedMs(_acquireStartTicks, nowTicks));
        }
        ResetAcquire();
    }

    internal void AccessLost(string cause, long nowTicks)
    {
        if (!_lossOpen
            && (_lossCount == 0 || ElapsedMs(_lossWindowStartTicks, nowTicks) > AccessLossWindowMs))
        {
            _lossWindowStartTicks = nowTicks;
            _lossCount = 0;
        }

        _lossCount++;
        _lastLossTicks = nowTicks;

        if (!_lossOpen && _lossCount >= AccessLossThreshold)
        {
            _lossOpen = true;
            DeckleVisionSource.Log.CaptureAccessIncident(
                cause, _lossCount, ElapsedMs(_lossWindowStartTicks, nowTicks));
        }
    }

    internal void Healthy(long nowTicks)
    {
        if (!_lossOpen) return;
        if (ElapsedMs(_lastLossTicks, nowTicks) < AccessQuietMs) return;

        DeckleVisionSource.Log.CaptureAccessRecovered(
            _lossCount, ElapsedMs(_lossWindowStartTicks, nowTicks));
        ResetLoss();
    }

    internal bool RecreateOpen => _recreateOpen;

    internal void RecreateFailed(int attempt, long nowTicks)
    {
        if (!_recreateStarted)
        {
            _recreateStarted = true;
            _recreateStartTicks = nowTicks;
        }

        _recreateAttempts = attempt;
    }

    internal void RecreateOpened() => _recreateOpen = true;

    internal long RecreateElapsedMs(long nowTicks)
        => _recreateStarted ? ElapsedMs(_recreateStartTicks, nowTicks) : 0;

    internal void RecreateEnded()
    {
        _recreateAttempts = 0;
        _recreateStartTicks = 0;
        _recreateStarted = false;
        _recreateOpen = false;
    }

    internal void AbandonOpen(long nowTicks)
    {
        if (_acquireOpen)
        {
            DeckleVisionSource.Log.CaptureIncidentAbandoned(
                CaptureIncidentKinds.AcquireFailures, _acquireFailures,
                ElapsedMs(_acquireStartTicks, nowTicks));
        }
        ResetAcquire();

        if (_lossOpen)
        {
            DeckleVisionSource.Log.CaptureIncidentAbandoned(
                CaptureIncidentKinds.AccessLoss, _lossCount,
                ElapsedMs(_lossWindowStartTicks, nowTicks));
        }
        ResetLoss();

        if (_recreateOpen)
        {
            DeckleVisionSource.Log.CaptureIncidentAbandoned(
                CaptureIncidentKinds.Recreate, _recreateAttempts,
                RecreateElapsedMs(nowTicks));
        }
        RecreateEnded();
    }

    private void ResetAcquire()
    {
        _acquireFailures = 0;
        _acquireStartTicks = 0;
        _acquireOpen = false;
    }

    private void ResetLoss()
    {
        _lossCount = 0;
        _lossWindowStartTicks = 0;
        _lastLossTicks = 0;
        _lossOpen = false;
    }

    private long ElapsedMs(long fromTicks, long toTicks)
        => (toTicks - fromTicks) * 1000L / _ticksPerSecond;
}
