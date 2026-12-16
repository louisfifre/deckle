using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Vad;

[EventSource(Name = "Deckle-Vad")]
public sealed class DeckleVadSource : DeckleEventSource
{
    public static readonly DeckleVadSource Log = new();

    private DeckleVadSource() { }

    private bool IsTrimDetailEnabled()
        => OperationalLogAdmission.IsScopedDetailEnabled(
            OperationalLogActivity.Transcription, this, EventLevel.Verbose, (EventKeywords)Keywords.Pipeline);

    public const int EvtSpeechTrimmed                       = 1;
    public const int EvtUtteranceDroppedNoSpeech            = 2;
    public const int EvtSpeechTrimVadLoaded                 = 3;
    public const int EvtSpeechTrimVadDownloadStart          = 5;
    public const int EvtSpeechTrimVadDownloadComplete       = 6;
    public const int EvtSpeechTrimNotReady                  = 7;
    public const int EvtSpeechTrimSettingsSnapshot          = 8;
    public const int EvtSpeechTrimVadLoadedDetail           = 9;
    public const int EvtSpeechTrimVadDownloadStartDetail    = 11;
    public const int EvtSpeechTrimVadDownloadCompleteDetail = 12;
    public const int EvtSpeechTrimVadLoadComplete           = 13;
    public const int EvtSpeechTrimUnavailable               = 14;
    public const int EvtSpeechTrimUnavailableDetail         = 15;
    public const int EvtSpeechTrimRecovered                 = 16;
    public const int EvtSpeechTrimVadFileDeleteFailed       = 17;
    public const int EvtSpeechTrimFailed                    = 18;
    public const int EvtSpeechTrimBounds                    = 19;

    [Event(EvtSpeechTrimBounds,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "utterance_index={0} | in_ms={1} | kept_ms={2} | leading_removed_ms={3} | trailing_removed_ms={4} | internal_removed_ms={5}")]
    public void SpeechTrimBounds(
        int utterance_index, int in_ms, int kept_ms,
        int leading_removed_ms, int trailing_removed_ms, int internal_removed_ms)
    {
        if (IsTrimDetailEnabled())
            WriteEvent(EvtSpeechTrimBounds, utterance_index, in_ms, kept_ms,
                leading_removed_ms, trailing_removed_ms, internal_removed_ms);
    }

    [Event(EvtSpeechTrimmed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "utterance_index={0} | in_samples={1} | out_samples={2} | speech_segments={3} | trim_ms={4}")]
    public void SpeechTrimmed(int utterance_index, int in_samples, int out_samples, int speech_segments, long trim_ms)
    {
        if (IsTrimDetailEnabled()) WriteEvent(EvtSpeechTrimmed, utterance_index, in_samples, out_samples, speech_segments, trim_ms);
    }

    [Event(EvtSpeechTrimSettingsSnapshot,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "threshold={0:F2} | min_speech_ms={1} | min_silence_ms={2} | speech_pad_ms={3}")]
    public void SpeechTrimSettingsSnapshot(double threshold, int min_speech_ms, int min_silence_ms, int speech_pad_ms)
    {
        if (IsTrimDetailEnabled()) WriteEvent(EvtSpeechTrimSettingsSnapshot, threshold, min_speech_ms, min_silence_ms, speech_pad_ms);
    }

    [Event(EvtUtteranceDroppedNoSpeech,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "utterance_index={0}")]
    public void UtteranceDroppedNoSpeech(int utterance_index)
    {
        if (IsTrimDetailEnabled()) WriteEvent(EvtUtteranceDroppedNoSpeech, utterance_index);
    }

    [Event(EvtSpeechTrimVadLoaded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Pipeline | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Silero VAD loaded")]
    public void SpeechTrimVadLoaded()
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimVadLoaded);
    }

    [Event(EvtSpeechTrimVadLoadedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "model_path={0}")]
    public void SpeechTrimVadLoadedDetail(string model_path)
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimVadLoadedDetail, PathRedaction.Redact(model_path));
    }

    [Event(EvtSpeechTrimVadLoadComplete,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "load_ms={0}")]
    public void SpeechTrimVadLoadComplete(long load_ms)
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimVadLoadComplete, load_ms);
    }

    [Event(EvtSpeechTrimUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)(Keywords.Pipeline | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Speech detection is unavailable, so recordings are transcribed with their silences\nreason={0} | ex_type={1} | ex_message={2}")]
    public void SpeechTrimUnavailable(string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimUnavailable, reason, ex_type, PathRedaction.Redact(ex_message));
    }

    [Event(EvtSpeechTrimUnavailableDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "reason={0} | model_path={1}")]
    public void SpeechTrimUnavailableDetail(string reason, string model_path)
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimUnavailableDetail, reason, PathRedaction.Redact(model_path));
    }

    [Event(EvtSpeechTrimRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Pipeline | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Speech trim is back on")]
    public void SpeechTrimRecovered(string previous_reason)
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimRecovered, previous_reason);
    }

    [Event(EvtSpeechTrimVadFileDeleteFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "model_path={0} | ex_type={1} | ex_message={2}")]
    public void SpeechTrimVadFileDeleteFailed(string model_path, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimVadFileDeleteFailed, PathRedaction.Redact(model_path), ex_type, PathRedaction.Redact(ex_message));
    }

    [Event(EvtSpeechTrimVadDownloadStart,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Downloading the Silero VAD model")]
    public void SpeechTrimVadDownloadStart()
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimVadDownloadStart);
    }

    [Event(EvtSpeechTrimVadDownloadStartDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "url={0}")]
    public void SpeechTrimVadDownloadStartDetail(string url)
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimVadDownloadStartDetail, url);
    }

    [Event(EvtSpeechTrimVadDownloadComplete,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Silero VAD model downloaded")]
    public void SpeechTrimVadDownloadComplete()
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimVadDownloadComplete);
    }

    [Event(EvtSpeechTrimVadDownloadCompleteDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "model_path={0}")]
    public void SpeechTrimVadDownloadCompleteDetail(string model_path)
    {
        if (IsEnabled()) WriteEvent(EvtSpeechTrimVadDownloadCompleteDetail, PathRedaction.Redact(model_path));
    }

    [Event(EvtSpeechTrimFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "utterance_index={0} | ex_type={1} | ex_message={2}")]
    public void SpeechTrimFailed(int utterance_index, string ex_type, string ex_message)
    {
        if (IsTrimDetailEnabled()) WriteEvent(EvtSpeechTrimFailed, utterance_index, ex_type, PathRedaction.Redact(ex_message));
    }

    [Event(EvtSpeechTrimNotReady,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A take runs untrimmed because speech trim is not ready")]
    public void SpeechTrimNotReady()
    {
        if (IsTrimDetailEnabled()) WriteEvent(EvtSpeechTrimNotReady);
    }
}
