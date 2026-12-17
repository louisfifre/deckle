using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription.Parakeet;

[EventSource(Name = "Deckle-Parakeet")]
public sealed class DeckleParakeetSource : DeckleEventSource
{
    public static readonly DeckleParakeetSource Log = new();

    private DeckleParakeetSource() { }

    public const int EvtModelLoadStarting          = 1;
    public const int EvtModelLoadStartingDetail    = 2;
    public const int EvtModelLoadFailed            = 3;
    public const int EvtModelLoadFailedDetail      = 4;
    public const int EvtModelOnGpu                 = 5;
    public const int EvtModelOnCpu                 = 6;
    public const int EvtModelGpuUnavailable        = 7;
    public const int EvtModelLoadComplete          = 8;
    public const int EvtTranscribeFailed           = 9;
    public const int EvtSegmentCallbackFailed      = 10;
    public const int EvtSegmentCallbackFailedDetail = 11;
    public const int EvtSegmentCallbackRecovered   = 12;
    public const int EvtTranscribeSummary          = 13;
    public const int EvtChunkDecoded               = 14;
    public const int EvtLexiconUnavailable         = 15;
    public const int EvtTranscribeGpuFallback      = 16;

    [Event(EvtModelLoadStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Loading the Parakeet model")]
    public void ModelLoadStarting(string model, string encoder_precision, bool use_gpu)
    {
        if (IsEnabled()) WriteEvent(EvtModelLoadStarting, model, encoder_precision, use_gpu);
    }

    [Event(EvtModelLoadStartingDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "path={0} | encoder_bytes={1}")]
    public void ModelLoadStartingDetail(string path, long encoder_bytes)
    {
        if (IsEnabled()) WriteEvent(EvtModelLoadStartingDetail, PathRedaction.Redact(path), encoder_bytes);
    }

    [Event(EvtModelLoadFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "reason={0} | model={1}")]
    public void ModelLoadFailed(string reason, string model)
    {
        if (IsEnabled()) WriteEvent(EvtModelLoadFailed, reason, model);
    }

    [Event(EvtModelLoadFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "reason={0} | path={1} | elapsed_ms={2} | use_gpu={3} | ex_type={4} | ex_message={5}")]
    public void ModelLoadFailedDetail(
        string reason, string path, long elapsed_ms, bool use_gpu, string ex_type, string ex_message)
    {
        if (IsEnabled())
            WriteEvent(EvtModelLoadFailedDetail, reason, PathRedaction.Redact(path), elapsed_ms, use_gpu, ex_type,
                PathRedaction.Redact(ex_message));
    }

    [Event(EvtModelOnGpu,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Parakeet encoder runs on the GPU")]
    public void ModelOnGpu(string device, string encoder_precision)
    {
        if (IsEnabled()) WriteEvent(EvtModelOnGpu, device, encoder_precision);
    }

    [Event(EvtModelOnCpu,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Parakeet encoder runs on the CPU, as the settings ask")]
    public void ModelOnCpu(string encoder_precision)
    {
        if (IsEnabled()) WriteEvent(EvtModelOnCpu, encoder_precision);
    }

    [Event(EvtModelGpuUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The GPU could not be used, the Parakeet encoder runs on the CPU\nreason={0} | ex_type={1}")]
    public void ModelGpuUnavailable(string reason, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtModelGpuUnavailable, reason, ex_type);
    }

    [Event(EvtModelLoadComplete,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "load_ms={0} | accelerator={1} | encoder_precision={2} | use_gpu={3} | fallback_reason={4}")]
    public void ModelLoadComplete(
        long load_ms, string accelerator, string encoder_precision, bool use_gpu, string fallback_reason)
    {
        if (IsEnabled())
            WriteEvent(EvtModelLoadComplete, load_ms, accelerator, encoder_precision, use_gpu, fallback_reason);
    }

    [Event(EvtTranscribeFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "reason={0} | step={1} | ex_type={2} | ex_message={3}")]
    public void TranscribeFailed(string reason, string step, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtTranscribeFailed, reason, step, ex_type, PathRedaction.Redact(ex_message));
    }

    [Event(EvtSegmentCallbackFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The segment callback failed, segments may be missing\nex_type={0} | ex_message={1}")]
    public void SegmentCallbackFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSegmentCallbackFailed, ex_type, PathRedaction.Redact(ex_message));
    }

    [Event(EvtSegmentCallbackFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "failures={0} | ex_type={1} | ex_message={2}")]
    public void SegmentCallbackFailedDetail(int failures, string ex_type, string ex_message)
    {
        if (!OperationalLogAdmission.IsDetailEnabled(
                OperationalLogActivity.Transcription,
                this,
                EventLevel.Verbose,
                (EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtSegmentCallbackFailedDetail, failures, ex_type, PathRedaction.Redact(ex_message));
    }

    [Event(EvtSegmentCallbackRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "The segment callback works again")]
    public void SegmentCallbackRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtSegmentCallbackRecovered);
    }

    [Event(EvtTranscribeSummary,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Summary,
           Version = 1,
           Message = "Parakeet transcribed the audio")]
    public void TranscribeSummary(
        double audio_s, int chunks, int chunks_done, int frames, int tokens, int segments,
        long encode_ms, long decode_ms, bool aborted, int boosted_tokens)
    {
        if (IsEnabled())
            WriteEvent(EvtTranscribeSummary, audio_s, chunks, chunks_done, frames, tokens, segments,
                encode_ms, decode_ms, aborted, boosted_tokens);
    }

    [Event(EvtLexiconUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The dictation lexicon could not be prepared, this take runs without it\nex_type={0} | ex_message={1}")]
    public void LexiconUnavailable(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtLexiconUnavailable, ex_type, PathRedaction.Redact(ex_message));
    }

    [Event(EvtTranscribeGpuFallback,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "The GPU failed during a take, the Parakeet encoder now runs on the CPU\nstep={0} | ex_type={1} | encoder_precision={2}")]
    public void TranscribeGpuFallback(string step, string ex_type, string encoder_precision)
    {
        if (IsEnabled()) WriteEvent(EvtTranscribeGpuFallback, step, ex_type, encoder_precision);
    }

    [Event(EvtChunkDecoded,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "chunk={0,3} | chunks={1,3} | offset_s={2,7:F2} | audio_s={3,6:F2} | frames={4,5} | tokens={5,5} | encode_ms={6,6} | decode_ms={7,6}")]
    public void ChunkDecoded(
        int chunk, int chunks, double offset_s, double audio_s, int frames, int tokens, long encode_ms, long decode_ms)
    {
        if (!OperationalLogAdmission.IsDetailEnabled(
                OperationalLogActivity.Transcription,
                this,
                EventLevel.Verbose,
                (EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtChunkDecoded, chunk, chunks, offset_s, audio_s, frames, tokens, encode_ms, decode_ms);
    }
}
