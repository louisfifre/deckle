using Deckle.Diagnostics;
using Deckle.Input;

namespace Deckle.Input.PrecisionScroll;

public sealed class PrecisionScrollRuntime : IDisposable
{
    internal static readonly TimeSpan RestartDelay = TimeSpan.FromSeconds(5);

    internal static readonly TimeSpan StableRun = TimeSpan.FromMinutes(5);

    private enum State { Off, Running, StartFailed, Restarting, StaysOff }

    private readonly Func<bool> _startHost;
    private readonly Action _stopHost;
    private readonly Func<IPrecisionScrollEngine> _createEngine;
    private readonly Action<string> _reportUnavailable;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly Func<long> _nowMs;

    private readonly object _gate = new();
    private State _state = State.Off;
    private bool _enabled;
    private PrecisionScrollTuning _tuning = new();
    private IPrecisionScrollEngine? _engine;
    private long _engineStartedMs;
    private bool _restartUsed;
    private bool _failureReported;
    private string? _incidentReason;
    private CancellationTokenSource? _restartCts;

    private int _generation;

    private Task _handling = Task.CompletedTask;
    private Task _restarting = Task.CompletedTask;

    public PrecisionScrollRuntime(IKeyboardInputHost host, Action<string> reportUnavailable)
        : this(
            host.Start,
            host.Stop,
            () => new PrecisionScrollEngine(host),
            reportUnavailable,
            Task.Delay,
            static () => Environment.TickCount64)
    {
    }

    internal PrecisionScrollRuntime(
        Func<bool> startHost,
        Action stopHost,
        Func<IPrecisionScrollEngine> createEngine,
        Action<string> reportUnavailable,
        Func<TimeSpan, CancellationToken, Task> delay,
        Func<long> nowMs)
    {
        _startHost = startHost;
        _stopHost = stopHost;
        _createEngine = createEngine;
        _reportUnavailable = reportUnavailable;
        _delay = delay;
        _nowMs = nowMs;
    }

    public void Apply(bool enabled, PrecisionScrollTuning? tuning)
    {
        lock (_gate)
        {
            _tuning = tuning ?? new PrecisionScrollTuning();
            bool toggled = enabled != _enabled;
            _enabled = enabled;

            if (toggled)
            {
                CloseIncident();
                _restartUsed = false;
            }

            if (!enabled)
            {
                StopEngine();
                _state = State.Off;
                return;
            }

            switch (_state)
            {
                case State.Off:
                case State.StartFailed:
                    TryStart();
                    break;
                case State.Running:
                    _engine?.SetTuning(_tuning);
                    break;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _enabled = false;
            StopEngine();
            _state = State.Off;
        }
    }

    internal Task Handling => Volatile.Read(ref _handling);
    internal Task Restarting => Volatile.Read(ref _restarting);

    private bool TryStart()
    {
        IPrecisionScrollEngine engine = _createEngine();
        engine.SetTuning(_tuning);
        int generation = ++_generation;
        engine.EndedOnItsOwn += reason => OnEnded(generation, reason);

        if (!_startHost())
        {
            Fail("host_start_failed");
            engine.Dispose();
            return false;
        }

        if (!engine.Start())
        {
            Fail("engine_start_failed");
            _stopHost();
            engine.Dispose();
            return false;
        }

        _engine = engine;
        _engineStartedMs = _nowMs();
        _state = State.Running;
        _failureReported = false;
        return true;
    }

    private void Fail(string reason)
    {
        _state = State.StartFailed;
        if (_failureReported) return;
        _failureReported = true;
        _reportUnavailable(reason);
    }

    private void StopEngine()
    {
        _restartCts?.Cancel();
        _restartCts = null;
        _generation++;

        IPrecisionScrollEngine? engine = _engine;
        _engine = null;
        if (engine is null) return;

        engine.Dispose();
        _stopHost();
    }

    private void OnEnded(int generation, string reason)
        => Volatile.Write(ref _handling, Task.Run(() => HandleEnded(generation, reason)));

    private void HandleEnded(int generation, string reason)
    {
        lock (_gate)
        {
            if (generation != _generation || _engine is null) return;

            long ranMs = _nowMs() - _engineStartedMs;
            StopEngine();
            if (ranMs >= StableRun.TotalMilliseconds)
                _restartUsed = false;

            if (_restartUsed)
            {
                StayOff(reason);
                return;
            }

            _restartUsed = true;
            _state = State.Restarting;
            DecklePrecisionScrollSource.Log.RestartScheduledDetail(
                reason, (long)RestartDelay.TotalMilliseconds);
            var cts = new CancellationTokenSource();
            _restartCts = cts;
            Volatile.Write(ref _restarting, RestartAfterDelayAsync(_generation, cts.Token));
        }
    }

    private async Task RestartAfterDelayAsync(int generation, CancellationToken ct)
    {
        try
        {
            await _delay(RestartDelay, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        lock (_gate)
        {
            if (ct.IsCancellationRequested || generation != _generation || _state != State.Restarting)
                return;

            if (!TryStart())
                StayOff("restart_failed");
        }
    }

    private void StayOff(string reason)
    {
        _state = State.StaysOff;
        _incidentReason = reason;
        DecklePrecisionScrollSource.Log.FellBackToNativeWheel(reason);
        UserIncidentRegistry.Instance.Open(UserIncidents.PrecisionScroll, reason);
    }

    private void CloseIncident()
    {
        string? previous = _incidentReason;
        if (previous is null) return;
        _incidentReason = null;
        DecklePrecisionScrollSource.Log.FallbackRecovered(previous);
        UserIncidentRegistry.Instance.Close(UserIncidents.PrecisionScroll);
    }
}
