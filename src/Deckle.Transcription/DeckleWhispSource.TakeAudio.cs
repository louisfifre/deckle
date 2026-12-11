using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtTakeAudioWriteFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Saving the take's audio failed, the dictation goes on without that part of it\nex_type={0} | ex_message={1}")]
    public void TakeAudioWriteFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioWriteFailed, ex_type, ex_message);
    }

    [Event(EvtTakeAudioWriteRetryFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "ex_type={0} | ex_message={1}")]
    public void TakeAudioWriteRetryFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioWriteRetryFailed, ex_type, ex_message);
    }

    [Event(EvtTakeAudioWriteRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "The take's audio is saved again")]
    public void TakeAudioWriteRecovered(int failures)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioWriteRecovered, failures);
    }

    [Event(EvtTakeAudioReadFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "ex_type={0} | ex_message={1}")]
    public void TakeAudioReadFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioReadFailed, ex_type, ex_message);
    }

    [Event(EvtTakeAudioDeleteFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A take's audio file could not be deleted, so it may be transcribed at the next launch\nex_type={0} | ex_message={1}")]
    public void TakeAudioDeleteFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioDeleteFailed, ex_type, ex_message);
    }

    [Event(EvtTakeAudioKept,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "The take's audio is kept for recovery at the next launch")]
    public void TakeAudioKept(string outcome, string reason, double audio_sec, long bytes)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioKept, outcome, reason, audio_sec, bytes);
    }

    [Event(EvtTakeAudioRecoveryStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Recovering an interrupted take from its audio")]
    public void TakeAudioRecoveryStarted(string work_id, double audio_sec, int records, bool tail_lost)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioRecoveryStarted, work_id, audio_sec, records, tail_lost);
    }

    [Event(EvtTakeAudioRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "The interrupted take was recovered from its audio")]
    public void TakeAudioRecovered(string work_id, int chars, double audio_sec, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioRecovered, work_id, chars, audio_sec, duration_ms);
    }

    [Event(EvtTakeAudioRecoveryFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The interrupted take could not be recovered from its audio\nwork_id={0} | reason={1} | ex_type={2} | kept={3} | duration_ms={4}")]
    public void TakeAudioRecoveryFailed(string work_id, string reason, string ex_type, bool kept, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioRecoveryFailed, work_id, reason, ex_type, kept, duration_ms);
    }

    [Event(EvtTakeAudioRecoverySkipped,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The interrupted take's audio was not transcribed\nreason={0} | kept={1}")]
    public void TakeAudioRecoverySkipped(string reason, bool kept)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioRecoverySkipped, reason, kept);
    }

    [Event(EvtTakeAudioAttemptExpired,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "A recovery attempt that never finished has expired, its audio is dropped\nage_hours={0:F1} | deleted={1}")]
    public void TakeAudioAttemptExpired(double age_hours, bool deleted)
    {
        if (IsEnabled()) WriteEvent(EvtTakeAudioAttemptExpired, age_hours, deleted);
    }
}
