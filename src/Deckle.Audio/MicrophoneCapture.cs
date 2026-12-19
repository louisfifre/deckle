using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Threading;
using Deckle.Audio;
using Deckle.Audio.Internal;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Audio;

public sealed class MicrophoneCapture : IMicrophoneCapture
{
    private readonly ICaptureEndpointProvider _provider;

    private readonly List<float> _rmsLog = new(capacity: 20 * 60 * 10);

    public event System.Action<float>? AudioLevel;

    public event System.Action<CaptureFrame>? Frame;

    public event System.Action<CaptureLevel>? Level;

    public event System.Action<CaptureSource>? Opened;

    public event System.Action? CaptureStarted;

    public event System.Action? LowAudioDetected;

    public MicrophoneCapture() : this(new PortAudioEndpointProvider())
    {
    }

    internal MicrophoneCapture(ICaptureEndpointProvider provider, Action<int>? sleep = null)
    {
        _provider = provider;
        _sleep = sleep;
    }

    private readonly Action<int>? _sleep;

    private const string ProbePurpose = "probe";

    public ProbeResult Probe(string endpointId)
    {
        CaptureOpenResult open = _provider.Open(endpointId ?? "", new CaptureOptions(Exclusive: false));
        if (open.Endpoint is null)
        {
            CaptureDeviceIdentity device = open.Device;
            DeckleAudioSource.Log.MicrophoneOpenFailed(
                ProbePurpose, open.FailedStage ?? "open", CaptureErrors.Format(open.ErrorCode), CaptureErrors.Name(open.ErrorCode),
                device.EndpointId, device.Name);
            uint code = unchecked((uint)open.ErrorCode);
            return new ProbeResult(false, ClassifyError(code), code, open.FailedStage);
        }

        open.Endpoint.Dispose();
        return new ProbeResult(true, MicErrorKind.None, 0);
    }

    public static MicErrorKind ClassifyError(uint code) => CaptureErrors.Classify(code);

    public static string FormatErrorCode(uint code) => CaptureErrors.Format(code);

    public static string ErrorName(uint code) => CaptureErrors.Name(code);

    public CaptureResult Record(IAudioRecordingHost host, CancellationToken ct)
    {
        string purpose = host.RecordingPurpose;
        string configuredEndpoint = host.AudioInputEndpointId ?? "";
        string workId = WorkId.Next();
        var startClock = System.Diagnostics.Stopwatch.StartNew();

        CaptureOpenResult open;
        try
        {
            open = _provider.Open(configuredEndpoint, new CaptureOptions(host.ExclusiveMode));
        }
        catch (System.Exception ex)
        {
            DeckleAudioSource.Log.RecordingFailed(
                purpose, ExceptionTypeName.Of(ex), ex.Message, startClock.ElapsedMilliseconds, workId);
            throw;
        }

        CaptureDeviceIdentity device = open.Device;
        foreach (CaptureModeFallback fallback in open.Fallbacks)
        {
            DeckleAudioSource.Log.CaptureModeFallback(
                purpose, fallback.Reason, CaptureErrors.Format(fallback.ErrorCode), CaptureErrors.Name(fallback.ErrorCode),
                device.EndpointId, device.Name);
        }

        if (open.Endpoint is null)
        {
            DeckleAudioSource.Log.MicrophoneOpenFailed(
                purpose, open.FailedStage ?? "open", CaptureErrors.Format(open.ErrorCode), CaptureErrors.Name(open.ErrorCode),
                device.EndpointId, device.Name);
            return MicError(unchecked((uint)open.ErrorCode));
        }

        ICaptureEndpoint endpoint = open.Endpoint;
        CaptureEndpointInfo info = endpoint.Info;
        DeckleAudioSource.Log.CaptureStarted(
            configuredEndpoint, info.InputLatencyMs, info.Exclusive, host.MaxRecordingDurationSeconds);

        int startCode;
        try
        {
            startCode = endpoint.Start();
        }
        catch (System.Exception ex)
        {
            DeckleAudioSource.Log.RecordingFailed(
                purpose, ExceptionTypeName.Of(ex), ex.Message, startClock.ElapsedMilliseconds, workId);
            endpoint.Dispose();
            throw;
        }

        if (startCode != 0)
        {
            DeckleAudioSource.Log.MicrophoneOpenFailed(
                purpose, "start", CaptureErrors.Format(startCode), CaptureErrors.Name(startCode),
                device.EndpointId, device.Name);
            endpoint.Dispose();
            return MicError(unchecked((uint)startCode));
        }

        DeckleAudioSource.Log.RecordingStarted(
            purpose, device.Name, device.EndpointId, device.IsDefault,
            info.Mode == CaptureMode.Raw ? "raw" : "default", info.Exclusive,
            info.Format.SampleRate, info.Format.Channels, workId);

        var takeClock = System.Diagnostics.Stopwatch.StartNew();
        PumpResult pump = default;
        bool pumped = false;
        try
        {
            Opened?.Invoke(new CaptureSource(
                device.Name, info.Mode, info.Exclusive, info.Format.SampleRate, info.Format.Channels, info.InputLatencyMs));
            CaptureStarted?.Invoke();

            _rmsLog.Clear();

            pump = CaptureLoop.Pump(
                endpoint:            endpoint,
                host:                host,
                rmsLog:              _rmsLog,
                audioLevelCallback:  rms => AudioLevel?.Invoke(rms),
                frameCallback:       Frame is null ? null : frame => Frame?.Invoke(frame),
                levelCallback:       Level is null ? null : level => Level?.Invoke(level),
                onLowAudioDetected:  () => LowAudioDetected?.Invoke(),
                workId:              workId,
                ct:                  ct,
                sleep:               _sleep);
            pumped = true;
        }
        catch (System.Exception ex)
        {
            DeckleAudioSource.Log.RecordingFailed(
                purpose, ExceptionTypeName.Of(ex), ex.Message, takeClock.ElapsedMilliseconds, workId);
            throw;
        }
        finally
        {
            endpoint.Dispose();

            if (pumped)
                ObserveRelease(pump.ReleaseStage, pump.ReleaseCode);
        }

        if (pump.Exit == LoopExit.DeviceLost)
        {
            DeckleAudioSource.Log.MicrophoneDeviceLost(
                purpose, CaptureErrors.Format(pump.LostCode), CaptureErrors.Name(pump.LostCode),
                device.EndpointId, device.Name, takeClock.ElapsedMilliseconds);
        }

        float[] pcm = pump.Pcm;
        double totalSec = pump.TotalSamples / (double)CapturePipeline.OutputRate;

        DeckleAudioSource.Log.RecordingCompleted(
            purpose, pump.Exit switch
            {
                LoopExit.CapHit     => "cap_hit",
                LoopExit.DeviceLost => "device_lost",
                _                   => "stop_requested",
            }, totalSec, workId);

        if (host.RetainsAudio && OperationalLogAdmission.IsScopedSummaryEnabled(
                OperationalLogActivity.Transcription,
                DeckleAudioSource.Log,
                EventLevel.Verbose,
                (EventKeywords)Keywords.Capture))
        {
            double aggSumSq = 0;
            double aggPeak  = 0;
            for (int i = 0; i < pcm.Length; i++)
            {
                double v = pcm[i];
                aggSumSq += v * v;
                double av = v < 0 ? -v : v;
                if (av > aggPeak) aggPeak = av;
            }
            double rmsAvg  = pcm.Length > 0 ? System.Math.Sqrt(aggSumSq / pcm.Length) : 0;
            double dbfsAvg = rmsAvg > 0 ? 20.0 * System.Math.Log10(rmsAvg) : -120.0;

            DeckleAudioSource.Log.CaptureCompleted(
                totalSec, pump.ReadsReceived, pcm.Length * sizeof(float),
                rmsAvg, aggPeak, dbfsAvg);
        }

        var tail = RecordingTailCalculator.ComputeTail(_rmsLog);
        if (tail is null)
        {
            DeckleAudioSource.Log.RecordingTooShortToMeasure();
        }
        else if (OperationalLogAdmission.IsScopedDetailEnabled(
                     OperationalLogActivity.Transcription,
                     DeckleAudioSource.Log,
                     EventLevel.Verbose,
                     (EventKeywords)Keywords.Capture))
        {
            DeckleAudioSource.Log.RecordingTailSummaryDetail(
                tail.Value.TailMs, tail.Value.TailDbfs, tail.Value.TailState);
        }

        var outcome = pump.Exit switch
        {
            LoopExit.CapHit => CaptureOutcome.CapHit,
            _               => CaptureOutcome.Completed,
        };

        return new CaptureResult(
            Pcm:           pcm,
            Outcome:       outcome,
            DrainDuration: pump.DrainDuration,
            ErrorCode:     0);
    }

    private static CaptureResult MicError(uint code) => new(
        Pcm:           System.Array.Empty<float>(),
        Outcome:       CaptureOutcome.MicError,
        DrainDuration: System.TimeSpan.Zero,
        ErrorCode:     code);

    private static readonly object s_releaseLock = new();
    private static int s_releaseFailures;

    private static void ObserveRelease(string? stage, int code)
    {
        lock (s_releaseLock)
        {
            if (stage is null)
            {
                if (s_releaseFailures == 0) return;
                DeckleAudioSource.Log.CaptureReleaseRecovered(s_releaseFailures);
                s_releaseFailures = 0;
                return;
            }

            s_releaseFailures++;
            if (s_releaseFailures == 1)
                DeckleAudioSource.Log.CaptureReleaseFailed(stage, CaptureErrors.Format(code), CaptureErrors.Name(code));
            DeckleAudioSource.Log.CaptureReleaseDetail(stage, CaptureErrors.Format(code), s_releaseFailures);
        }
    }

    public void Dispose()
    {
    }
}
