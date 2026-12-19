using System.Runtime.InteropServices;
using Deckle.Audio;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Transcription;
using Deckle.Vad;
using Deckle.Localization;

namespace Deckle.Transcription;

public enum TranscriptionOutcome { None, ClipboardOnly, SavedToFile }

public enum PipelineState { Idle, Starting, Recording, Stopping, Transcribing, Disposed }

public enum StatusPhase
{
    LoadingModel,
    Ready,
    Recording,
    Transcribing,
    Rewriting,
    ModelNotReady,
    Failed,
}

public enum ToggleResult
{
    Started,
    Stopped,
    IgnoredBusy,
    IgnoredDisposed,
}

public sealed partial class TranscriptionEngine : IDisposable
{
    public event Action<string>?  StatusChanged;

    public event Action<TranscriptionOutcome>? TranscriptionFinished;

    public event Action? FileTranscriptionStarted;

    public event Action<float>? AudioLevel;

    public event Action<UtteranceProgress>? UtteranceProgressChanged;

    public event Action<TranscriptionSegment>? NewSegment;

    public event Action<StatusPhase>? StatusPhaseChanged;

    private void RaiseStatus(StatusPhase phase, string status)
    {
        StatusChanged?.Invoke(status);
        StatusPhaseChanged?.Invoke(phase);
    }

    private void RaiseFinished(TranscriptionOutcome outcome)
    {
        TranscriptionFinished?.Invoke(outcome);
    }

    private const int FB_INFO          = 0;
    private const int FB_WARN          = 1;
    private const int FB_ERROR         = 2;
    private const int FB_REPLACEMENT   = 0;
    private const int FB_OVERLAY       = 1;

    private static void EmitUserFeedback(int severity, string title, string body, int role = FB_REPLACEMENT)
        => DeckleWhispSource.Log.UserFeedbackEmitted(severity, title, body, role);

    private readonly IRewriteService _rewrite;

    private readonly IAsrBackend _backend;

    private volatile string? _takeProfileId;
    private string? TakeProfileId => _takeProfileId;

    private int _state = (int)PipelineState.Idle;

    private CancellationTokenSource? _recordCts;

    private CancellationTokenSource? _drainCts;

    private readonly ManualResetEventSlim _idleEvent = new(initialState: true);

    private Thread? _worker;

    private readonly object _lifecycleLock = new();

    private readonly FileTranscriptionQueue _fileTranscriptionQueue = new();

    private string          _transcriptionId   = "";

    private readonly object _idleUnloadLock = new();
    private System.Threading.Timer? _idleTimer;
    private const int MODEL_IDLE_TIMEOUT_MS = 5 * 60 * 1000;

    private long _modelLoadMs;

    private long _primeMs;

    private int _primeFailure;

    private string? _selfStopReason;

    private int _microphoneIncidentOpen;
    private int _modelIncidentOpen;
    private string _modelIncidentWorkId = "";

    private void OpenMicrophoneIncident(string phase, uint errorCode)
    {
        if (Interlocked.Exchange(ref _microphoneIncidentOpen, 1) != 0) return;
        DeckleWhispSource.Log.MicrophoneUnavailable(phase, MicrophoneCapture.FormatErrorCode(errorCode));
        UserIncidentRegistry.Instance.Open(UserIncidents.Microphone, phase);
    }

    private void CloseMicrophoneIncident()
    {
        if (Interlocked.Exchange(ref _microphoneIncidentOpen, 0) == 0) return;
        DeckleWhispSource.Log.MicrophoneRecovered();
        UserIncidentRegistry.Instance.Close(UserIncidents.Microphone);
    }

    private void OpenModelIncident(
        string workId, string reason, string exType, string exMessage,
        string modelPath = "", bool useGpu = false)
    {
        if (Interlocked.Exchange(ref _modelIncidentOpen, 1) != 0)
        {
            DeckleWhispSource.Log.ModelLoadRetryFailed(workId, reason, exType, exMessage);
            return;
        }
        _modelIncidentWorkId = workId;
        DeckleWhispSource.Log.ModelUnavailable(workId, reason, modelPath, useGpu, exType, exMessage);
        UserIncidentRegistry.Instance.Open(UserIncidents.SpeechModel, reason);
    }

    private string? CloseModelIncident()
    {
        if (Interlocked.Exchange(ref _modelIncidentOpen, 0) == 0) return null;
        UserIncidentRegistry.Instance.Close(UserIncidents.SpeechModel);
        return _modelIncidentWorkId;
    }

    private System.Diagnostics.Stopwatch? _recordingSw;

    private System.Diagnostics.Stopwatch? _hotkeySw;
    private System.TimeSpan _recordDrainDuration;
    private System.Diagnostics.Stopwatch? _stopToPipelineSw;
    private long _stopTimestamp;

    private volatile bool _disposed;

    public bool IsReady => _backend.IsModelLoaded;

    public bool IsBusy
    {
        get
        {
            var s = (PipelineState)Volatile.Read(ref _state);
            return s != PipelineState.Idle && s != PipelineState.Disposed;
        }
    }

    public bool IsRecording =>
        (PipelineState)Volatile.Read(ref _state) == PipelineState.Recording;

    private readonly ITranscriptionEngineHost _host;

    private readonly IMicrophoneCapture _capture;

    private readonly IClipboardWriter _clipboard;

    private readonly RecordingHostAdapter _recordingHost;

    private readonly DictationRecoveryStore? _recovery;

    private readonly ISystemAwakeRequest _systemAwake;

    private readonly VadService? _vadService;

    private readonly Func<VoiceJudge?> _voiceJudges;

    public TranscriptionEngine(
        ITranscriptionEngineHost host,
        IAsrBackend backend,
        IRewriteService? rewrite = null,
        DictationRecoveryStore? recovery = null,
        TakeAudioRecoveryStore? takeAudio = null)
        : this(
            host,
            backend,
            new MicrophoneCapture(),
            Win32ClipboardWriter.Instance,
            rewrite,
            recovery,
            takeAudio,
            PowerSystemAwakeRequest.Instance,
            new VadService(() => host.ResolveModelsDirectory()))
    {
    }

    internal TranscriptionEngine(
        ITranscriptionEngineHost host,
        IAsrBackend backend,
        IMicrophoneCapture capture,
        IClipboardWriter clipboard,
        IRewriteService? rewrite = null,
        DictationRecoveryStore? recovery = null,
        TakeAudioRecoveryStore? takeAudio = null,
        ISystemAwakeRequest? systemAwake = null,
        VadService? vadService = null,
        Func<VoiceJudge?>? voiceJudges = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentNullException.ThrowIfNull(capture);
        ArgumentNullException.ThrowIfNull(clipboard);

        _host = host;
        _backend = backend;
        _capture = capture;
        _clipboard = clipboard;
        _recovery = recovery;
        _takeAudio = takeAudio;
        _systemAwake = systemAwake ?? NoSystemAwakeRequest.Instance;
        _vadService = vadService;
        _voiceJudges = voiceJudges ?? CreateSileroJudge;

        _rewrite = rewrite ?? new RewriteService();

        _recordingHost = new RecordingHostAdapter(_host);
        _capture.AudioLevel += rms => AudioLevel?.Invoke(rms);
        _capture.CaptureStarted += OnCaptureStarted;
        _capture.LowAudioDetected += OnCaptureLowAudioDetected;
    }

    private void OnCaptureLowAudioDetected()
    {
        DeckleWhispSource.Log.RecordingLowAudio();
        EmitUserFeedback(FB_WARN,
            Loc.Get("Engine_LowAudio_Title"),
            Loc.Get("Engine_LowAudio_Body"),
            FB_OVERLAY);
    }

    private sealed class RecordingHostAdapter : IAudioRecordingHost
    {
        private readonly ITranscriptionEngineHost _h;
        public RecordingHostAdapter(ITranscriptionEngineHost h) { _h = h; }
        public string AudioInputEndpointId     => _h.Audio.AudioInputEndpointId;
        public int  MaxRecordingDurationSeconds => _h.Audio.MaxRecordingDurationSeconds;
        public double VoiceLevelDbfs            => _h.Audio.VoiceLevelDbfs;
        public bool ExclusiveMode               => _h.Audio.ExclusiveMode;
    }


    private const int DISPOSE_WORKER_JOIN_TIMEOUT_MS = 30_000;

    public void Dispose()
    {
        PipelineState prevState;
        Thread? worker;
        lock (_lifecycleLock)
        {
            if (_disposed) return;
            _disposed = true;

            prevState = (PipelineState)Volatile.Read(ref _state);
            Interlocked.Exchange(ref _state, (int)PipelineState.Disposed);

            try { _recordCts?.Cancel(); }
            catch (ObjectDisposedException) { }

            try { _drainCts?.Cancel(); }
            catch (ObjectDisposedException) { }

            worker = _worker;
        }
        _fileTranscriptionQueue.Complete();

        bool joinTimedOut = false;
        if (worker is not null && worker.IsAlive)
        {
            DeckleWhispSource.Log.DisposeStart(prevState.ToString(), DISPOSE_WORKER_JOIN_TIMEOUT_MS);
            var swJoin = System.Diagnostics.Stopwatch.StartNew();
            bool joined = worker.Join(DISPOSE_WORKER_JOIN_TIMEOUT_MS);
            swJoin.Stop();
            if (!joined)
            {
                joinTimedOut = true;
                DeckleWhispSource.Log.DisposeWorkerJoinTimeout();
                DeckleWhispSource.Log.DisposeWorkerJoinTimeoutDetail(swJoin.ElapsedMilliseconds);
            }
            else
            {
                DeckleWhispSource.Log.DisposeWorkerJoined(swJoin.ElapsedMilliseconds);
            }
        }

        CancelRewriteJobs();

        _idleTimer?.Dispose();

        if (!joinTimedOut)
            _backend.Dispose();

        _capture.Dispose();

        _vadService?.Dispose();
    }
}
