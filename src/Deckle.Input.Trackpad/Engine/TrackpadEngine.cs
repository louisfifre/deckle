using Deckle.Input;

namespace Deckle.Input.Trackpad;

public sealed class TrackpadEngine : IDisposable
{
    private const double MaxFrameDeltaRatio = 0.08;

    private const double BaseScale = 0.25;

    private const double GraceDelayMs = 0;

    private const double FourthFingerWindowMs = 20;

    private const double LateFourthFingerWindowMs = 200;

    private const double StartThresholdRatio = 0.001;

    private readonly RawInputHost _host;
    private readonly MouseInjector _injector = new();
    private readonly ThreeFingerDragRecognizer _recognizer = new();
    private readonly System.Threading.Timer _deadlineTimer;
    private readonly object _gate = new();

    private bool _running;
    private double _dragStartedMs;
    private int _dragMoves;
    private bool _traceDrag;
    private bool _injectionIncidentOpen;
    private long _drags;

    public TrackpadEngine(RawInputHost host)
    {
        _host = host;
        _deadlineTimer = new System.Threading.Timer(
            OnDeadlineTimer, null, Timeout.Infinite, Timeout.Infinite);

        _recognizer.HoverStarted   += OnHoverStarted;
        _recognizer.DragStarted    += OnDragStarted;
        _recognizer.DragMoved      += OnDragMoved;
        _recognizer.DragEnded      += OnDragEnded;
        _recognizer.DragWithdrawn  += OnDragWithdrawn;
        _recognizer.HoverAbandoned += OnHoverAbandoned;
        _recognizer.TapIgnored     += OnTapIgnored;
    }

    public void Start()
    {
        bool touchpad;
        lock (_gate)
        {
            if (_running) return;
            _running = true;
            _drags = 0;

            ApplyThresholds();
            _host.FrameAssembled      += OnFrame;
            _host.TouchpadConnected   += OnTouchpadConnected;
            _host.TouchpadDisconnected += OnTouchpadDisconnected;
            touchpad = _host.Touchpad is not null;
        }
        DeckleTrackpadSource.Log.EngineStarted(
            TrackpadSettingsService.Instance.Current.DragSpeed, touchpad);
    }

    public void Stop()
    {
        long drags;
        lock (_gate)
        {
            if (!_running) return;
            _running = false;

            _host.FrameAssembled      -= OnFrame;
            _host.TouchpadConnected   -= OnTouchpadConnected;
            _host.TouchpadDisconnected -= OnTouchpadDisconnected;

            _deadlineTimer.Change(Timeout.Infinite, Timeout.Infinite);
            _recognizer.Cancel("engine-stopped");
            if (_injectionIncidentOpen)
                EndInjectionIncident("engine_stopped");
            drags = _drags;
        }
        DeckleTrackpadSource.Log.EngineStopped("completed", drags);
    }

    public void Dispose()
    {
        Stop();
        _deadlineTimer.Dispose();
    }

    private void OnFrame(ContactFrame frame)
    {
        lock (_gate)
        {
            if (!_running) return;
            ApplyPressGuards(_recognizer, TrackpadSettingsService.Instance.Current);
            _recognizer.ProcessFrame(frame);
            ArmDeadlineTimer();
        }
    }

    private void OnDeadlineTimer(object? state)
    {
        lock (_gate)
        {
            if (!_running) return;
            ApplyPressGuards(_recognizer, TrackpadSettingsService.Instance.Current);
            _recognizer.Tick(RawInputHost.NowMs);
            ArmDeadlineTimer();
        }
    }

    private void ArmDeadlineTimer()
    {
        if (_recognizer.NextDeadlineMs is double deadline)
        {
            double due = Math.Max(1, deadline - RawInputHost.NowMs);
            _deadlineTimer.Change((int)Math.Ceiling(due), Timeout.Infinite);
        }
        else
        {
            _deadlineTimer.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }

    private void OnHoverStarted() => _injector.MarkPressOrigin();

    private void OnHoverAbandoned(string reason, double elapsedMs)
    {
        _injector.ClearPressOrigin();
        if (DeckleTrackpadSource.IsInputActivityDetailEnabled(
                System.Diagnostics.Tracing.EventLevel.Verbose,
                (System.Diagnostics.Tracing.EventKeywords)Deckle.Diagnostics.Keywords.Capture))
        {
            DeckleTrackpadSource.Log.PressWithheld(reason, Math.Round(elapsedMs, 0));
        }
    }

    private void OnDragStarted()
    {
        _drags++;
        _traceDrag = DeckleTrackpadSource.IsInputActivityDetailEnabled(
            System.Diagnostics.Tracing.EventLevel.Verbose,
            (System.Diagnostics.Tracing.EventKeywords)Deckle.Diagnostics.Keywords.Capture);
        if (_traceDrag)
        {
            _dragStartedMs = RawInputHost.NowMs;
            _dragMoves = 0;
        }

        if (_injector.PressPrimary())
            CloseInjectionIncident();
        else
            LogInjectionFailure("press");
        if (_traceDrag)
            DeckleTrackpadSource.Log.DragStarted();
    }

    private void OnDragMoved(double dx, double dy)
    {
        var settings = TrackpadSettingsService.Instance.Current;
        double scale = BaseScale * settings.DragSpeed;

        if (_injector.MoveRelative(dx * scale, dy * scale))
            CloseInjectionIncident();
        else
            LogInjectionFailure("move");
        if (_traceDrag && DeckleTrackpadSource.IsInputActivityDetailEnabled(
                System.Diagnostics.Tracing.EventLevel.Verbose,
                (System.Diagnostics.Tracing.EventKeywords)Deckle.Diagnostics.Keywords.Capture))
            _dragMoves++;
    }

    private void OnDragEnded(string reason) => EndInjectedDrag(reason, atPress: false);

    private void OnDragWithdrawn() => EndInjectedDrag("fourth-finger-withdrawn", atPress: true);

    private void EndInjectedDrag(string reason, bool atPress)
    {
        bool released = atPress ? _injector.ReleasePrimaryAtPress() : _injector.ReleasePrimary();
        if (released)
            CloseInjectionIncident();
        else
        {
            LogInjectionFailure("release");
            DeckleTrackpadSource.Log.PrimaryReleaseFailed(_injector.LastError);
        }
        if (_traceDrag && DeckleTrackpadSource.IsInputActivityDetailEnabled(
                System.Diagnostics.Tracing.EventLevel.Verbose,
                (System.Diagnostics.Tracing.EventKeywords)Deckle.Diagnostics.Keywords.Capture))
        {
            DeckleTrackpadSource.Log.DragEnded(
                reason, Math.Round(RawInputHost.NowMs - _dragStartedMs, 0), _dragMoves);
        }
        _traceDrag = false;
    }

    private void LogInjectionFailure(string action)
    {
        if (_injectionIncidentOpen) return;
        _injectionIncidentOpen = true;
        DeckleTrackpadSource.Log.InjectionFailed(action, _injector.LastError);
    }

    private void CloseInjectionIncident()
    {
        if (!_injectionIncidentOpen) return;
        EndInjectionIncident("injection_succeeded");
    }

    private void EndInjectionIncident(string reason)
    {
        _injectionIncidentOpen = false;
        DeckleTrackpadSource.Log.InjectionIncidentEnded(reason);
    }

    private static void OnTapIgnored()
    {
        if (DeckleTrackpadSource.IsInputActivityDetailEnabled(
                System.Diagnostics.Tracing.EventLevel.Verbose,
                (System.Diagnostics.Tracing.EventKeywords)Deckle.Diagnostics.Keywords.Capture))
        {
            DeckleTrackpadSource.Log.TapIgnored();
        }
    }

    private void OnTouchpadConnected(TouchpadCapabilities caps)
    {
        lock (_gate) { if (_running) ApplyThresholds(); }
    }

    private void OnTouchpadDisconnected()
    {
        lock (_gate)
        {
            if (!_running) return;
            _deadlineTimer.Change(Timeout.Infinite, Timeout.Infinite);
            _recognizer.Cancel("touchpad-disconnected");
        }
    }

    private void ApplyThresholds()
    {
        var caps = _host.Touchpad;
        int xRange = caps?.XRange > 0 ? caps.XRange : 4096;

        _recognizer.GraceDelayMs         = GraceDelayMs;
        _recognizer.FourthFingerWindowMs = FourthFingerWindowMs;
        _recognizer.LateFourthFingerWindowMs = LateFourthFingerWindowMs;
        _recognizer.StartThresholdUnits  = StartThresholdRatio * xRange;
        _recognizer.MaxFrameDeltaUnits   = MaxFrameDeltaRatio * xRange;
        ApplyPressGuards(_recognizer, TrackpadSettingsService.Instance.Current);
    }

    internal static void ApplyPressGuards(ThreeFingerDragRecognizer recognizer, TrackpadSettings settings)
    {
        recognizer.PressDelayMs = Math.Clamp(
            settings.PressDelayMs, TrackpadSettings.MinPressDelayMs, TrackpadSettings.MaxPressDelayMs);

        double distancePx = Math.Clamp(
            settings.PressDistancePx, TrackpadSettings.MinPressDistancePx, TrackpadSettings.MaxPressDistancePx);
        double unitsToPx = BaseScale * Math.Max(settings.DragSpeed, 0.01);
        recognizer.PressDistanceUnits = distancePx / unitsToPx;
    }
}
