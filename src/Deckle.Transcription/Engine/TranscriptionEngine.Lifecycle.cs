using System.Runtime.InteropServices;
using Deckle.Audio;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private static string SettingsPageLabel() =>
        Loc.GetFrom(PageStrings, "SettingsModuleNavLabel");

    private const string PageStrings = "Deckle.Transcription.Views";

    private bool LoadModel(bool silentStatus = false)
    {
        if (!silentStatus) RaiseStatus(StatusPhase.LoadingModel, Loc.Get("Status_LoadingModel"));
        string workId = WorkId.Next();
        if (Volatile.Read(ref _modelIncidentOpen) != 0)
            DeckleWhispSource.Log.ModelLoadRetrying(workId);
        else
            DeckleWhispSource.Log.ModelLoading(workId);

        ModelLoadResult result;
        try
        {
            result = _backend.LoadModelAsync(CancellationToken.None)
                .GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            OpenModelIncident(workId, "load_exception", ExceptionTypeName.Of(ex), ex.Message);
            EmitUserFeedback(FB_ERROR,
                Loc.Get("Engine_ModelLoadFailed_Title"),
                Loc.Format("Engine_ModelLoadFailed_Body_Format", SettingsPageLabel()),
                FB_REPLACEMENT);
            if (!silentStatus) RaiseStatus(StatusPhase.Ready, Loc.Get("Status_Ready"));
            return false;
        }

        if (!result.Success)
        {
            OpenModelIncident(workId, result.ErrorReason ?? "load_failed", "", "",
                result.ModelPath ?? "", result.GpuRequested);
            if (result.ErrorReason == "file_not_found")
            {
                EmitUserFeedback(FB_ERROR,
                    Loc.Get("Engine_SpeechModelNotFound_Title"),
                    Loc.Format("Engine_SpeechModelNotFound_Body_Format", SettingsPageLabel()),
                    FB_REPLACEMENT);
            }
            else
            {
                EmitUserFeedback(FB_ERROR,
                    Loc.Get("Engine_ModelLoadFailed_Title"),
                    Loc.Format("Engine_ModelLoadFailed_Body_Format", SettingsPageLabel()),
                    FB_REPLACEMENT);
            }
            if (!silentStatus) RaiseStatus(StatusPhase.Ready, Loc.Get("Status_Ready"));
            return false;
        }

        _modelLoadMs = result.LoadDurationMs;

        string device = result.Accelerator ?? "unknown";
        if (CloseModelIncident() is { } incidentId)
            DeckleWhispSource.Log.ModelRecovered(incidentId, result.LoadDurationMs, device);
        else
            DeckleWhispSource.Log.ModelLoaded(workId, result.LoadDurationMs, device);

        if (!silentStatus) RaiseStatus(StatusPhase.Ready, Loc.Get("Status_Ready"));
        return true;
    }

    private bool EnsureModelLoaded(bool silentStatus = false)
    {
        lock (_idleUnloadLock)
        {
            if (_backend.IsModelLoaded) return true;
            DeckleWhispSource.Log.ModelOnDemandLoad();
            return LoadModel(silentStatus);
        }
    }

    private void UnloadModel()
    {
        lock (_idleUnloadLock)
        {
            var state = (PipelineState)Volatile.Read(ref _state);
            if (state != PipelineState.Idle)
            {
                DeckleWhispSource.Log.ModelIdleUnloadSkipped(state.ToString());
                return;
            }
            if (!_backend.IsModelLoaded) return;

            _backend.UnloadModel();
            DeckleWhispSource.Log.ModelUnloaded(MODEL_IDLE_TIMEOUT_MS / 1000);
            if ((PipelineState)Volatile.Read(ref _state) == PipelineState.Idle)
            {
                RaiseStatus(StatusPhase.Ready, Loc.Get("Status_Ready"));
            }
        }
    }

    private void ResetIdleTimer()
    {
        if (_idleTimer is null)
            _idleTimer = new System.Threading.Timer(_ =>
            {
                try { UnloadModel(); }
                catch (Exception ex)
                {
                    DeckleWhispSource.Log.ModelIdleUnloadFailed(ExceptionTypeName.Of(ex), ex.Message);
                }
            }, null, MODEL_IDLE_TIMEOUT_MS, Timeout.Infinite);
        else
            _idleTimer.Change(MODEL_IDLE_TIMEOUT_MS, Timeout.Infinite);
        DeckleWhispSource.Log.ModelIdleTimerSet(MODEL_IDLE_TIMEOUT_MS / 1000);
    }

    private float[]? TryLoadWarmupClip()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds", "speech.wav");
        try
        {
            if (!File.Exists(path))
            {
                DeckleWhispSource.Log.WarmupClipMissing();
                DeckleWhispSource.Log.WarmupClipMissingDetail(path);
                return null;
            }

            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length < 44
                || bytes[0]  != 'R' || bytes[1]  != 'I' || bytes[2]  != 'F' || bytes[3]  != 'F'
                || bytes[8]  != 'W' || bytes[9]  != 'A' || bytes[10] != 'V' || bytes[11] != 'E'
                || bytes[12] != 'f' || bytes[13] != 'm' || bytes[14] != 't' || bytes[15] != ' '
                || bytes[36] != 'd' || bytes[37] != 'a' || bytes[38] != 't' || bytes[39] != 'a')
            {
                DeckleWhispSource.Log.WarmupClipHeaderInvalid();
                DeckleWhispSource.Log.WarmupClipHeaderInvalidDetail(path);
                return null;
            }

            int audioFormat   = BitConverter.ToInt16(bytes, 20);
            int numChannels   = BitConverter.ToInt16(bytes, 22);
            int sampleRate    = BitConverter.ToInt32(bytes, 24);
            int bitsPerSample = BitConverter.ToInt16(bytes, 34);
            int dataSize      = BitConverter.ToInt32(bytes, 40);

            if (audioFormat != 1 || numChannels != 1 || sampleRate != 16000 || bitsPerSample != 16)
            {
                DeckleWhispSource.Log.WarmupClipSampleMismatch();
                DeckleWhispSource.Log.WarmupClipSampleMismatchDetail(audioFormat, numChannels, sampleRate, bitsPerSample);
                return null;
            }

            int sampleCount = dataSize / 2;
            float[] samples = new float[sampleCount];
            int offset = 44;
            for (int i = 0; i < sampleCount; i++)
            {
                short s = BitConverter.ToInt16(bytes, offset);
                samples[i] = s / 32768f;
                offset += 2;
            }
            return samples;
        }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.WarmupClipLoadFailed(ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
    }

    private Task<bool> BeginPrime(CancellationToken primeCt)
    {
        Volatile.Write(ref _primeFailure, (int)PrimeFailure.None);
        return Task.Run(() => EnsurePrimed(primeCt));
    }

    private enum PrimeFailure
    {
        None,

        ModelLoad,

        TestFailed,
    }

    private PrimeFailure ReadPrimeFailure() => (PrimeFailure)Volatile.Read(ref _primeFailure);

    private static void EmitTranscriptionUnavailable() =>
        EmitUserFeedback(FB_ERROR,
            Loc.Get("Engine_TranscriptionUnavailable_Title"),
            Loc.Get("Engine_TranscriptionUnavailable_Body"),
            FB_REPLACEMENT);

    private async Task<bool> AwaitPrime(Task<bool> primeTask, string gatePhase)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        bool primed;
        try
        {
            primed = await primeTask.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.WarmupFailed(
                WorkId.Next(), "prime_exception", ExceptionTypeName.Of(ex), ex.Message, sw.ElapsedMilliseconds);
            Volatile.Write(ref _primeFailure, (int)PrimeFailure.TestFailed);
            return false;
        }
        sw.Stop();
        if (_primeMs > 0)
            DeckleWhispSource.Log.PrimeOverlap(_primeMs, sw.ElapsedMilliseconds, gatePhase);
        return primed;
    }

    private bool EnsurePrimed(CancellationToken ct)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        string warmupId = WorkId.Next();
        DeckleWhispSource.Log.WarmupStart(warmupId);

        try
        {
            return RunPrime(ct, sw, warmupId);
        }
        catch (OperationCanceledException)
        {
            DeckleWhispSource.Log.WarmupCancelled(warmupId, sw.ElapsedMilliseconds);
            return false;
        }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.WarmupFailed(warmupId, "prime_exception", ExceptionTypeName.Of(ex), ex.Message, sw.ElapsedMilliseconds);
            Volatile.Write(ref _primeFailure, (int)PrimeFailure.TestFailed);
            return false;
        }
    }

    private bool RunPrime(CancellationToken ct, System.Diagnostics.Stopwatch sw, string warmupId)
    {
        if (!EnsureModelLoaded(silentStatus: true))
            return FailPrimeOnModelLoad(warmupId, sw);
        if (ct.IsCancellationRequested)
        {
            DeckleWhispSource.Log.WarmupCancelled(warmupId, sw.ElapsedMilliseconds);
            return false;
        }

        float[] warmupBuffer = TryLoadWarmupClip() ?? new float[25_600];

        for (int attempt = 1; ; attempt++)
        {
            PrimeTestOutcome test = RunPrimeTest(warmupBuffer, ct);
            if (test.Cancelled)
            {
                DeckleWhispSource.Log.WarmupCancelled(warmupId, sw.ElapsedMilliseconds);
                return false;
            }
            if (test.Failure is not { } failure) break;

            SystemMemorySnapshot memory = SystemMemorySnapshot.Read();
            DeckleWhispSource.Log.WarmupTestFailed(
                warmupId, attempt, failure.Reason, failure.ExType, failure.ExMessage, failure.ResultCode,
                memory.AvailablePhysicalBytes, memory.TotalPhysicalBytes,
                memory.AvailableCommitBytes, memory.CommitLimitBytes,
                sw.ElapsedMilliseconds);

            if (attempt == 2)
            {
                DeckleWhispSource.Log.WarmupFailed(warmupId, "test_failed", "", "", sw.ElapsedMilliseconds);
                Volatile.Write(ref _primeFailure, (int)PrimeFailure.TestFailed);
                return false;
            }

            lock (_idleUnloadLock) { _backend.UnloadModel(); }
            if (!EnsureModelLoaded(silentStatus: true))
                return FailPrimeOnModelLoad(warmupId, sw);
            if (ct.IsCancellationRequested)
            {
                DeckleWhispSource.Log.WarmupCancelled(warmupId, sw.ElapsedMilliseconds);
                return false;
            }
        }

        _primeMs = sw.ElapsedMilliseconds;
        DeckleWhispSource.Log.WarmupComplete(warmupId, _primeMs);
        return true;
    }

    private bool FailPrimeOnModelLoad(string warmupId, System.Diagnostics.Stopwatch sw)
    {
        DeckleWhispSource.Log.WarmupFailed(warmupId, "model_load_failed", "", "", sw.ElapsedMilliseconds);
        Volatile.Write(ref _primeFailure, (int)PrimeFailure.ModelLoad);
        return false;
    }

    private readonly record struct PrimeTestOutcome(bool Cancelled, PrimeTestFailure? Failure);

    private readonly record struct PrimeTestFailure(
        string Reason, string ExType, string ExMessage, int ResultCode);

    private PrimeTestOutcome RunPrimeTest(float[] warmupBuffer, CancellationToken ct)
    {
        try
        {
            TranscriptionResult result = _backend.TranscribeAsync(
                    warmupBuffer,
                    static _ => { },
                    ct,
                    new TranscriptionContext(PrimingText: null, EmitPreamble: false))
                .GetAwaiter().GetResult();

            if (ct.IsCancellationRequested)
                return new PrimeTestOutcome(Cancelled: true, Failure: null);

            if (result.ResultCode != 0 && !result.Aborted)
            {
                return new PrimeTestOutcome(false, new PrimeTestFailure(
                    "bad_result", "", result.ErrorReason ?? "", result.ResultCode));
            }
            return new PrimeTestOutcome(false, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new PrimeTestOutcome(Cancelled: true, Failure: null);
        }
        catch (Exception ex)
        {
            return new PrimeTestOutcome(false, new PrimeTestFailure(
                "exception", ExceptionTypeName.Of(ex), ex.Message, 0));
        }
    }

}
