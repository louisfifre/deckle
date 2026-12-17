using System.Diagnostics;
using Deckle.Composition;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Lighting;
using Deckle.Vision;

namespace Deckle.Lighting.Ambient;

public sealed partial class AmbientEngine : IAsyncDisposable
{

    private const int HeartbeatIntervalMs = 5000;

    private readonly IAmbientEngineHost _host;

    private ScreenCaptureService? _capture;
    private HueBridgeClient? _bridgeClient;
    private ILightOutput? _output;
    private FrameSampler? _sampler;

    private ScreenCaptureService? _frameProcessingEpisodeCapture;
    private long _frameProcessingLastFailureTicks;
    private long _frameProcessingActiveFailureTicks;
    private int _frameProcessingFailures;
    private bool _frameProcessingIncidentOpen;
    private bool _frameProcessingIncidentEnded;
    private int _frameProcessingStopRequested;

    private CancellationTokenSource? _cts;
    private Task? _pushLoopTask;
    private long _startTimestamp;
    private bool _disposed;

    private string _stopReason = "user";
    private string? _startAbortReason;
    private int _stopRequested;

    private string _runId = "";

    private readonly object _lifecycleLock = new();
    private bool _abortRequested;

    private Task? _stopCleanupTask;

    private Dictionary<string, LightColor>? _multiLastPushed;

    private IReadOnlyList<LightDescriptor>? _multiLights;

    private IReadOnlyDictionary<string, LightZone>? _suggestedZones;
    private int _pushRateHz = 15;
    private int _pushIntervalMs = 1000 / 15;
    private bool _requiresContinuousColorUpdates;

    private long _pushedCount;
    private long _droppedCount;
    private int _pushConsecutiveFailures;
    private long _pushFailureStartTimestamp;
    private bool _pushIncidentOpen;
    private string _pushFailureType = "none";
    private string _pushFailureMessage = "none";

    private readonly AmbientHeartbeatWindow _heartbeatWindow = new();
    private int  _hbTicks;
    private int  _hbPushed;
    private int  _hbDropped;
    private int  _hbUnmappedLights;
    private long _hbSkippedSlots;
    private int  _hbPushFailures;

    private List<double>? _hbPushDurationsMs;

    private double _saturationBoost       = 1.0;
    private double _brightnessCurveX1     = 0.42;
    private double _brightnessCurveY1     = 0.00;
    private double _brightnessCurveX2     = 1.00;
    private double _brightnessCurveY2     = 1.00;
    private bool   _minBrightnessEnabled  = true;
    private int    _minBrightness         = 0;
    private int    _changeThreshold       = 0;
    private BorderThicknessMode _borderMode   = BorderThicknessMode.Share;
    private double              _borderDepth  = 0.33;
    private int                 _borderCells  = 8;
    private double _smoothingAlpha       = 1.0;

    private readonly AmbientColorSmoother _smoother = new();

    private readonly AmbientBlackLatch _blackLatch = new();

    private long _lastTickTimestamp;
    private double _tickDtSeconds;

    private readonly Dictionary<string, LightColor> _emittedColors = new();
    private readonly object _emittedLock = new();

    public IReadOnlyDictionary<string, LightColor> SnapshotEmittedColors()
    {
        lock (_emittedLock)
        {
            return new Dictionary<string, LightColor>(_emittedColors);
        }
    }

    public event Action? EmittedColorsChanged;

    public static AmbientEngine? Current { get; private set; }

    public AmbientEngine(IAmbientEngineHost host)
    {
        _host = host;
        Current = this;
    }

    public bool IsRunning { get; private set; }

    public IReadOnlyList<LightDescriptor>? MultiLights => _multiLights;

    public IReadOnlyDictionary<string, LightZone> EffectiveZones()
    {
        var lights = _multiLights;
        return lights is null
            ? new Dictionary<string, LightZone>()
            : LightZoneAssignment.ResolveAll(
                lights.Select(l => l.Id), _host.Ambient.LightZones, _suggestedZones);
    }

    public SampledFrame? LatestSample => _sampler?.LatestSample;
    public int   GridCols     => _sampler?.GridCols ?? 0;
    public int   GridRows     => _sampler?.GridRows ?? 0;
    public bool  IsHdr        => _sampler?.IsHdr ?? false;
    public float ContentPeak  => _sampler?.ContentPeak ?? 1f;

    public Windows.Graphics.SizeInt32? SourceSize
        => _capture is { IsRunning: true } capture ? capture.ContentSize : null;

    public long CapturedFrames
        => _capture is { IsRunning: true } capture ? capture.FrameCount : 0;

    public bool HasOutput => _output is not null;

    public AmbientStartFailure LastStartFailure { get; private set; }

    private AmbientEngineState _state = AmbientEngineState.Off;
    public  AmbientEngineState State => _state;
    public event Action<AmbientEngineState>? StateChanged;

    private void SetState(AmbientEngineState newState)
    {
        _state = newState;
        try { StateChanged?.Invoke(newState); }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.StateChangedSubscriberThrew(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void AbortStartOrStop(string reason, Action log)
    {
        bool stopNow;
        string? ignoredWhy = null;
        lock (_lifecycleLock)
        {
            var state = _state;
            if (state == AmbientEngineState.Off || state == AmbientEngineState.Stopping)
                ignoredWhy = "already_stopping";
            else if (_abortRequested)
                ignoredWhy = "abort_pending";

            if (ignoredWhy is null)
            {
                _abortRequested = true;
                _stopReason = reason;
                stopNow = IsRunning;
                if (!stopNow) _startAbortReason = reason;
            }
            else
            {
                stopNow = false;
            }
        }

        if (ignoredWhy is not null)
        {
            DeckleAmbientSource.Log.PipelineAbortIgnoredDetail(reason, ignoredWhy);
            return;
        }

        log();

        if (stopNow) Task.Run(Stop);
    }
    private void ThrowIfStartAbortRequested()
    {
        if (_startAbortReason is { } reason)
            throw new InvalidOperationException($"Ambient start aborted by upstream stop: {reason}");
    }

    private void CommitRunningOrThrow()
    {
        lock (_lifecycleLock)
        {
            ThrowIfStartAbortRequested();
            IsRunning = true;
        }
    }

}
