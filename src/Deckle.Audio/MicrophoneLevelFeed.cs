namespace Deckle.Audio;

public sealed class MicrophoneLevelFeed
{
    public static readonly TimeSpan DeviceReleaseTimeout = TimeSpan.FromSeconds(3);

    private readonly Func<IMicrophoneCapture> _createCapture;
    private readonly Func<IAudioRecordingHost> _host;
    private readonly Action<float> _onLevel;
    private readonly Action<MicrophoneLevelFeedFailure> _onFailed;
    private readonly Action? _onOpened;
    private readonly Action? _onClosed;
    private readonly Action<CaptureLevel>? _onPulse;
    private readonly Action<CaptureSource>? _onSource;

    private readonly object _gate = new();
    private Run? _current;
    private Thread? _lastThread;

    public MicrophoneLevelFeed(
        Func<IMicrophoneCapture> createCapture,
        Func<IAudioRecordingHost> host,
        Action<float> onLevel,
        Action<MicrophoneLevelFeedFailure> onFailed,
        Action? onOpened = null,
        Action? onClosed = null,
        Action<CaptureLevel>? onPulse = null,
        Action<CaptureSource>? onSource = null)
    {
        _createCapture = createCapture;
        _host = host;
        _onLevel = onLevel;
        _onFailed = onFailed;
        _onOpened = onOpened;
        _onClosed = onClosed;
        _onPulse = onPulse;
        _onSource = onSource;
    }

    public bool IsRunning
    {
        get { lock (_gate) return _current is not null; }
    }

    public bool Start()
    {
        IAudioRecordingHost host = _host();
        lock (_gate)
        {
            if (_current is not null) return false;

            var run = new Run(host, _lastThread);
            var thread = new Thread(() => Capture(run))
            {
                IsBackground = true,
                Name = "Deckle.Audio.MicrophoneLevelFeed",
            };
            _current = run;
            _lastThread = thread;
            _onOpened?.Invoke();
            thread.Start();
            return true;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_current is not { } run) return;
            _current = null;
            run.Closed = true;
            _onClosed?.Invoke();
            run.Cancellation.Cancel();
        }
    }

    private void Capture(Run run)
    {
        MicrophoneLevelFeedFailure? failure = null;
        try
        {
            run.Predecessor?.Join(DeviceReleaseTimeout);
            if (!run.Cancellation.IsCancellationRequested)
            {
                using var capture = _createCapture();
                capture.AudioLevel += rms => Deliver(run, rms);
                if (_onPulse is { } onPulse) capture.Level += level => DeliverUnderGate(run, onPulse, level);
                if (_onSource is { } onSource) capture.Opened += source => DeliverUnderGate(run, onSource, source);
                CaptureResult result = capture.Record(run.Host, run.Cancellation.Token);
                failure = FailureOf(result, run.Cancellation.IsCancellationRequested);
            }
        }
        catch (Exception ex)
        {
            failure = new MicrophoneLevelFeedFailure(MicrophoneProblem.Faulted, 0, ex.GetType().Name);
        }

        Finish(run, failure);
    }

    private void Deliver(Run run, float rms)
    {
        lock (_gate)
        {
            if (run.Closed) return;
            _onLevel(rms);
        }
    }

    private void DeliverUnderGate<T>(Run run, Action<T> sink, T value)
    {
        lock (_gate)
        {
            if (run.Closed) return;
            sink(value);
        }
    }

    private void Finish(Run run, MicrophoneLevelFeedFailure? failure)
    {
        lock (_gate)
        {
            bool wasOpen = !run.Closed;
            run.Closed = true;
            if (ReferenceEquals(_current, run)) _current = null;
            run.Cancellation.Dispose();
            if (!wasOpen) return;
            _onClosed?.Invoke();
            if (failure is { } failed) _onFailed(failed);
        }
    }

    internal static MicrophoneLevelFeedFailure? FailureOf(CaptureResult result, bool stopped)
    {
        if (result.Outcome == CaptureOutcome.MicError)
        {
            var problem = MicrophoneCapture.ClassifyError(result.ErrorCode) switch
            {
                MicErrorKind.NotDetected => MicrophoneProblem.NotDetected,
                MicErrorKind.InUse       => MicrophoneProblem.InUse,
                _                        => MicrophoneProblem.Unavailable,
            };
            return new MicrophoneLevelFeedFailure(problem, result.ErrorCode);
        }
        return stopped ? null : new MicrophoneLevelFeedFailure(MicrophoneProblem.Ended);
    }

    private sealed class Run(IAudioRecordingHost host, Thread? predecessor)
    {
        public IAudioRecordingHost Host { get; } = host;
        public Thread? Predecessor { get; } = predecessor;
        public CancellationTokenSource Cancellation { get; } = new();
        public bool Closed { get; set; }
    }
}
