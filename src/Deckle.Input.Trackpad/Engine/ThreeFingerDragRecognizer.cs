namespace Deckle.Input.Trackpad;

internal enum DragPhase
{
    Idle,
    Engaged,
    Hovering,
    Dragging,
    Grace,
}

internal sealed class ThreeFingerDragRecognizer
{
    public double GraceDelayMs { get; set; }

    public double StartThresholdUnits { get; set; } = 50;

    public double PressDelayMs { get; set; }

    public double PressDistanceUnits { get; set; } = double.PositiveInfinity;

    public double FourthFingerWindowMs { get; set; }

    public double LateFourthFingerWindowMs { get; set; }

    public double MaxFrameDeltaUnits { get; set; } = double.MaxValue;

    public event Action? HoverStarted;
    public event Action? DragStarted;
    public event Action<double, double>? DragMoved;
    public event Action<string>? DragEnded;
    public event Action? DragWithdrawn;
    public event Action<string, double>? HoverAbandoned;
    public event Action? TapIgnored;

    public DragPhase Phase { get; private set; } = DragPhase.Idle;

    public double? GraceDeadlineMs { get; private set; }

    public double? PressDeadlineMs => Phase == DragPhase.Hovering
        ? _engagedAtMs + (DistanceReached ? Math.Min(PressDelayMs, FourthFingerWindowMs) : PressDelayMs)
        : null;

    public double? NextDeadlineMs => PressDeadlineMs ?? GraceDeadlineMs;

    private readonly Dictionary<int, (int X, int Y)> _lastTips = new();
    private int _lastTipCount;
    private double _engagedAtMs;
    private double _engagedTravelX;
    private double _engagedTravelY;

    public void ProcessFrame(ContactFrame frame)
    {
        int tips = frame.TipCount;

        switch (Phase)
        {
            case DragPhase.Idle:
                if (tips == 3 && _lastTipCount < 3)
                {
                    Phase = DragPhase.Engaged;
                    _engagedAtMs = frame.TimestampMs;
                    _engagedTravelX = 0;
                    _engagedTravelY = 0;
                    CaptureTips(frame);
                }
                break;

            case DragPhase.Engaged:
                if (tips != 3)
                {
                    if (tips < 3) TapIgnored?.Invoke();
                    ToIdle();
                    break;
                }

                if (TryMatchedDelta(frame, out double dx, out double dy))
                {
                    _engagedTravelX += dx;
                    _engagedTravelY += dy;
                    if (EngagedTravel >= StartThresholdUnits)
                    {
                        if (PressDue(frame.TimestampMs))
                        {
                            Phase = DragPhase.Dragging;
                            DragStarted?.Invoke();
                        }
                        else
                        {
                            Phase = DragPhase.Hovering;
                            HoverStarted?.Invoke();
                        }
                        DragMoved?.Invoke(_engagedTravelX, _engagedTravelY);
                    }
                }
                CaptureTips(frame);
                break;

            case DragPhase.Hovering:
                if (tips != 3)
                {
                    AbandonHover(tips > 3 ? "fourth-finger" : "lifted", frame.TimestampMs);
                    break;
                }

                if (TryMatchedDelta(frame, out dx, out dy))
                {
                    _engagedTravelX += dx;
                    _engagedTravelY += dy;
                    DragMoved?.Invoke(dx, dy);
                }
                CaptureTips(frame);

                if (PressDue(frame.TimestampMs))
                    CommitPress();
                break;

            case DragPhase.Dragging:
                if (tips > 3)
                {
                    if (frame.TimestampMs - _engagedAtMs < LateFourthFingerWindowMs)
                        WithdrawDrag();
                    else
                        EndDrag("fourth-finger");
                    break;
                }

                if (tips < 3)
                {
                    Phase = DragPhase.Grace;
                    GraceDeadlineMs = frame.TimestampMs + GraceDelayMs;
                    _lastTips.Clear();
                    break;
                }

                if (TryMatchedDelta(frame, out dx, out dy))
                    DragMoved?.Invoke(dx, dy);
                CaptureTips(frame);
                break;

            case DragPhase.Grace:
                if (frame.TimestampMs >= GraceDeadlineMs)
                {
                    EndDrag("grace-expired");
                    break;
                }

                if (tips > 3)
                {
                    EndDrag("fourth-finger");
                    break;
                }

                if (tips == 3)
                {
                    Phase = DragPhase.Dragging;
                    GraceDeadlineMs = null;
                    CaptureTips(frame);
                }
                break;
        }

        _lastTipCount = tips;
    }

    public void Tick(double nowMs)
    {
        if (Phase == DragPhase.Hovering && PressDue(nowMs))
            CommitPress();
        else if (Phase == DragPhase.Grace && GraceDeadlineMs is not null && nowMs >= GraceDeadlineMs)
            EndDrag("grace-expired");
    }

    public void Cancel(string reason)
    {
        if (Phase is DragPhase.Dragging or DragPhase.Grace)
            EndDrag(reason);
        else if (Phase == DragPhase.Hovering)
            AbandonHover(reason, _engagedAtMs);
        else
            ToIdle();
        _lastTipCount = 0;
    }

    private double EngagedTravel =>
        Math.Sqrt(_engagedTravelX * _engagedTravelX + _engagedTravelY * _engagedTravelY);

    private bool DistanceReached => EngagedTravel >= PressDistanceUnits;

    private bool PressDue(double nowMs)
    {
        double elapsed = nowMs - _engagedAtMs;
        return elapsed >= PressDelayMs
            || (elapsed >= FourthFingerWindowMs && DistanceReached);
    }

    private void CommitPress()
    {
        Phase = DragPhase.Dragging;
        DragStarted?.Invoke();
    }

    private void AbandonHover(string reason, double nowMs)
    {
        double elapsed = Math.Max(0, nowMs - _engagedAtMs);
        ToIdle();
        HoverAbandoned?.Invoke(reason, elapsed);
    }

    private void EndDrag(string reason)
    {
        ToIdle();
        DragEnded?.Invoke(reason);
    }

    private void WithdrawDrag()
    {
        ToIdle();
        DragWithdrawn?.Invoke();
    }

    private void ToIdle()
    {
        Phase = DragPhase.Idle;
        GraceDeadlineMs = null;
        _lastTips.Clear();
        _engagedTravelX = 0;
        _engagedTravelY = 0;
    }

    private bool TryMatchedDelta(ContactFrame frame, out double dx, out double dy)
    {
        double sumX = 0, sumY = 0;
        int matched = 0;

        foreach (var contact in frame.Contacts)
        {
            if (!contact.Tip) continue;
            if (!_lastTips.TryGetValue(contact.Id, out var last)) continue;
            sumX += contact.X - last.X;
            sumY += contact.Y - last.Y;
            matched++;
        }

        if (matched == 0)
        {
            dx = 0; dy = 0;
            return false;
        }

        dx = sumX / matched;
        dy = sumY / matched;
        return Math.Sqrt(dx * dx + dy * dy) <= MaxFrameDeltaUnits;
    }

    private void CaptureTips(ContactFrame frame)
    {
        _lastTips.Clear();
        foreach (var contact in frame.Contacts)
            if (contact.Tip)
                _lastTips[contact.Id] = (contact.X, contact.Y);
    }
}
