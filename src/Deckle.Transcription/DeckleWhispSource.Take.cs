using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtTakeStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Take started")]
    public void TakeStarted(string work_id, string kind, string transcription_id)
    {
        if (IsEnabled()) WriteEvent(EvtTakeStarted, work_id, kind, transcription_id);
    }

    [Event(EvtTakeEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Take ended")]
    public void TakeEnded(string work_id, string outcome, string reason, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtTakeEnded, work_id, outcome, reason, duration_ms);
    }
}

public static class TakeKinds
{
    public const string Dictation = "dictation";

    public const string File = "file";

    public const string AudioRecovery = "audio_recovery";
}

public static class TakeOutcomes
{
    public const string ClipboardOnly = "clipboard_only";

    public const string SavedToFile = "saved_to_file";

    public const string ReturnedToCaller = "returned_to_caller";

    public const string None = "none";

    public const string Failed = "failed";

    public const string Abandoned = "abandoned";
}

public static class TakeEndReasons
{
    public const string Delivered = "delivered";

    public const string MicrophoneError = "microphone_error";

    public const string StateLost = "state_lost";

    public const string ModelNotLoaded = "model_not_loaded";

    public const string ModelNotReady = "model_not_ready";

    public const string EmptyAudio = "empty_audio";

    public const string NoText = "no_text";

    public const string TranscriptionFailed = "transcription_failed";

    public const string TranscriptionUnavailable = "transcription_unavailable";

    public const string Incomplete = "incomplete";

    public const string CopyFailed = "copy_failed";

    public const string WriteFailed = "write_failed";

    public const string PipelineCrashed = "pipeline_crashed";

    public const string Cancelled = "cancelled";

    public const string WorkerExit = "worker_exit";
}
