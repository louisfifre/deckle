namespace Deckle.Diagnostics;

public static class HotLoops
{
    public static readonly LoopPulse WhispStreamingHeartbeat = new("whisp_streaming_heartbeat");
    public static readonly LoopPulse AnytypeHealthProbe = new("anytype_health_probe");
}

public sealed class LoopPulse
{
    public const int WindowSeconds = 60;

    private static readonly object RegistryGate = new();
    private static readonly List<LoopPulse> Registry = [];
    private static Timer? s_timer;

    private readonly object _gate = new();
    private long _count;
    private int _armed;
    private long _lastTotal;
    private long _lastEvaluatedMs = Environment.TickCount64;
    private bool _expectedBefore;
    private bool _stalled;
    private long _stalledSinceMs;

    public LoopPulse(string loop)
    {
        Loop = loop;
        Register(this);
    }

    public string Loop { get; }

    public long Total => Interlocked.Read(ref _count);

    public void Tick() => Interlocked.Increment(ref _count);

    public IDisposable Arm()
    {
        Interlocked.Increment(ref _armed);
        return new ArmedScope(this);
    }

    internal void Evaluate(long nowMs)
    {
        lock (_gate)
        {
            long total = Interlocked.Read(ref _count);
            long delta = total - _lastTotal;
            _lastTotal = total;
            long windowMs = nowMs - _lastEvaluatedMs;
            _lastEvaluatedMs = nowMs;

            bool expected = Volatile.Read(ref _armed) > 0;
            bool expectedBefore = _expectedBefore;
            _expectedBefore = expected;

            if (delta > 0)
            {
                if (_stalled) Settle("resumed", nowMs);
                return;
            }

            if (_stalled)
            {
                if (!expected) Settle("stopped", nowMs);
                return;
            }

            if (expected && expectedBefore)
            {
                _stalled = true;
                _stalledSinceMs = nowMs - windowMs;
                DeckleHotLoopSource.Log.LoopStalled(Loop, WindowSecondsOf(windowMs), total);
            }
        }
    }

    private static int WindowSecondsOf(long windowMs) => (int)Math.Round(windowMs / 1000.0);

    private void Settle(string reason, long nowMs)
    {
        _stalled = false;
        DeckleHotLoopSource.Log.LoopRecovered(Loop, reason, (int)Math.Round((nowMs - _stalledSinceMs) / 1000.0));
    }

    private static void Register(LoopPulse pulse)
    {
        lock (RegistryGate)
        {
            Registry.Add(pulse);
            s_timer ??= new Timer(
                static _ => EvaluateAll(),
                state: null,
                dueTime: TimeSpan.FromSeconds(WindowSeconds),
                period: TimeSpan.FromSeconds(WindowSeconds));
        }
    }

    private static void EvaluateAll()
    {
        long nowMs = Environment.TickCount64;
        LoopPulse[] pulses;
        lock (RegistryGate) pulses = [.. Registry];
        foreach (LoopPulse pulse in pulses)
        {
            try { pulse.Evaluate(nowMs); }
            catch (Exception) { }
        }
    }

    private sealed class ArmedScope(LoopPulse owner) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                Interlocked.Decrement(ref owner._armed);
        }
    }
}