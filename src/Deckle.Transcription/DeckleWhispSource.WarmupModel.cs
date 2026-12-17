using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtWarmupClipMissing,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The warmup clip is missing, the model warms up on silence")]
    public void WarmupClipMissing()
    {
        if (IsEnabled()) WriteEvent(EvtWarmupClipMissing);
    }

    [Event(EvtWarmupClipMissingDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "path={0}")]
    public void WarmupClipMissingDetail(string path)
    {
        if (IsEnabled()) WriteEvent(EvtWarmupClipMissingDetail, path);
    }

    [Event(EvtWarmupClipHeaderInvalid,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The warmup clip has an invalid header, so the model warms up on silence")]
    public void WarmupClipHeaderInvalid()
    {
        if (IsEnabled()) WriteEvent(EvtWarmupClipHeaderInvalid);
    }

    [Event(EvtWarmupClipHeaderInvalidDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "path={0}")]
    public void WarmupClipHeaderInvalidDetail(string path)
    {
        if (IsEnabled()) WriteEvent(EvtWarmupClipHeaderInvalidDetail, path);
    }

    [Event(EvtWarmupClipSampleMismatch,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The warmup clip is not in the expected audio format, so the model warms up on silence")]
    public void WarmupClipSampleMismatch()
    {
        if (IsEnabled()) WriteEvent(EvtWarmupClipSampleMismatch);
    }

    [Event(EvtWarmupClipSampleMismatchDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "audio_format={0} | num_channels={1} | sample_rate={2} | bits_per_sample={3}")]
    public void WarmupClipSampleMismatchDetail(int audio_format, int num_channels, int sample_rate, int bits_per_sample)
    {
        if (IsEnabled()) WriteEvent(EvtWarmupClipSampleMismatchDetail, audio_format, num_channels, sample_rate, bits_per_sample);
    }

    [Event(EvtWarmupClipLoadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The warmup clip could not be loaded, the model warms up on silence\nex_type={0} | ex_message={1}")]
    public void WarmupClipLoadFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtWarmupClipLoadFailed, ex_type, ex_message);
    }

    [Event(EvtWarmupStart,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Warmup start")]
    public void WarmupStart(string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtWarmupStart, work_id);
    }

    [Event(EvtWarmupComplete,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Warmup complete")]
    public void WarmupComplete(string work_id, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtWarmupComplete, work_id, elapsed_ms);
    }

    [Event(EvtWarmupCancelled,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Warmup cancelled")]
    public void WarmupCancelled(string work_id, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtWarmupCancelled, work_id, elapsed_ms);
    }

    [Event(EvtWarmupFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The transcription model could not be warmed up\nwork_id={0} | reason={1} | ex_type={2} | ex_message={3} | elapsed_ms={4}")]
    public void WarmupFailed(string work_id, string reason, string ex_type, string ex_message, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtWarmupFailed, work_id, reason, ex_type, ex_message, elapsed_ms);
    }

    [Event(EvtWarmupTestFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The warm-up inference failed\nwork_id={0} | attempt={1} | reason={2} | ex_type={3} | ex_message={4} | result_code={5} | avail_phys_bytes={6} | total_phys_bytes={7} | avail_commit_bytes={8} | commit_limit_bytes={9} | elapsed_ms={10}")]
    public void WarmupTestFailed(
        string work_id, int attempt, string reason, string ex_type, string ex_message, int result_code,
        long avail_phys_bytes, long total_phys_bytes, long avail_commit_bytes, long commit_limit_bytes, long elapsed_ms)
    {
        if (IsEnabled())
            WriteEvent(EvtWarmupTestFailed, work_id, attempt, reason, ex_type, ex_message, result_code,
                avail_phys_bytes, total_phys_bytes, avail_commit_bytes, commit_limit_bytes, elapsed_ms);
    }

    [Event(EvtPrimeOverlap,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "prime_ms={0} | gate_wait_ms={1} | gate_phase={2}")]
    public void PrimeOverlap(long prime_ms, long gate_wait_ms, string gate_phase)
    {
        if (IsEnabled()) WriteEvent(EvtPrimeOverlap, prime_ms, gate_wait_ms, gate_phase);
    }

    [Event(EvtModelLoading,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Loading model")]
    public void ModelLoading(string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtModelLoading, work_id);
    }

    [Event(EvtModelLoadRetrying,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "work_id={0}")]
    public void ModelLoadRetrying(string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtModelLoadRetrying, work_id);
    }

    [Event(EvtModelUnavailable,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The transcription model could not be loaded, so dictation cannot be transcribed\nwork_id={0} | reason={1} | model_path={2} | use_gpu={3} | ex_type={4} | ex_message={5}")]
    public void ModelUnavailable(string work_id, string reason, string model_path, bool use_gpu, string ex_type, string ex_message)
    {
        if (IsEnabled())
            WriteEvent(EvtModelUnavailable, work_id, reason, PathRedaction.Redact(model_path), use_gpu, ex_type, ex_message);
    }

    [Event(EvtModelLoadRetryFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "work_id={0} | reason={1} | ex_type={2} | ex_message={3}")]
    public void ModelLoadRetryFailed(string work_id, string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtModelLoadRetryFailed, work_id, reason, ex_type, ex_message);
    }

    [Event(EvtModelRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Transcription model availability recovered")]
    public void ModelRecovered(string work_id, long load_ms, string device)
    {
        if (IsEnabled()) WriteEvent(EvtModelRecovered, work_id, load_ms, device);
    }

    [Event(EvtModelLoaded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Model loaded")]
    public void ModelLoaded(string work_id, long load_ms, string device)
    {
        if (IsEnabled()) WriteEvent(EvtModelLoaded, work_id, load_ms, device);
    }

    [Event(EvtModelOnDemandLoad,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The speech model loads on demand")]
    public void ModelOnDemandLoad()
    {
        if (IsEnabled()) WriteEvent(EvtModelOnDemandLoad);
    }

    [Event(EvtModelIdleUnloadSkipped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "state={0}")]
    public void ModelIdleUnloadSkipped(string state)
    {
        if (IsEnabled()) WriteEvent(EvtModelIdleUnloadSkipped, state);
    }

    [Event(EvtModelIdleUnloadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The idle model unload failed, the model stays loaded\nex_type={0} | ex_message={1}")]
    public void ModelIdleUnloadFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtModelIdleUnloadFailed, ex_type, ex_message);
    }

    [Event(EvtModelUnloadedMilestone,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Model unloaded")]
    public void ModelUnloadedMilestone()
    {
        if (IsEnabled()) WriteEvent(EvtModelUnloadedMilestone);
    }

    [Event(EvtModelUnloaded,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "idle_s={0}")]
    public void ModelUnloaded(int idle_s)
    {
        if (IsEnabled()) WriteEvent(EvtModelUnloaded, idle_s);
    }

    [Event(EvtModelIdleTimerSet,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "idle_s={0}")]
    public void ModelIdleTimerSet(int idle_s)
    {
        if (IsEnabled()) WriteEvent(EvtModelIdleTimerSet, idle_s);
    }

}
