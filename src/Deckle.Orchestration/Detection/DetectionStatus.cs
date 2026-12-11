namespace Deckle.Orchestration;

public sealed record DetectionStatus(bool ProcessTraceAvailable, bool ForegroundMonitorPresent)
{
    public bool NoticesOnlyAtForeground => !ProcessTraceAvailable;
}
