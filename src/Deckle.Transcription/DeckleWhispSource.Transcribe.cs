using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtHotkeyToggleIgnored,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "state={0}")]
    public void HotkeyToggleIgnored(string state)
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyToggleIgnored, state);
    }

    [Event(EvtHotkeyStartingCASLost,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Recording did not start because the dictation engine was stopping")]
    public void HotkeyStartingCASLost()
    {
        if (IsEnabled()) WriteEvent(EvtHotkeyStartingCASLost);
    }

    [Event(EvtMicrophoneUnavailable,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Capture,
           Version = 3,
           Message = "The microphone is unavailable, so dictation cannot record until it comes back\nphase={0} | error_code={1}")]
    public void MicrophoneUnavailable(string phase, string error_code)
    {
        if (IsEnabled()) WriteEvent(EvtMicrophoneUnavailable, phase, error_code);
    }

    [Event(EvtMicrophoneRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Microphone access recovered")]
    public void MicrophoneRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtMicrophoneRecovered);
    }

    [Event(EvtRecordingLowAudio,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "No voice rose above the voice level in the first 5 seconds, so a warning was shown on screen")]
    public void RecordingLowAudio()
    {
        if (IsEnabled()) WriteEvent(EvtRecordingLowAudio);
    }

    [Event(EvtWorkerStarted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "worker={0}")]
    public void WorkerStarted(string worker)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline)) WriteEvent(EvtWorkerStarted, worker);
    }

    [Event(EvtWorkerStopped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "worker={0} | reached_idle={1}")]
    public void WorkerStopped(string worker, bool reached_idle)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline)) WriteEvent(EvtWorkerStopped, worker, reached_idle);
    }

    [Event(EvtPipelineCrashed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Transcription stopped on an unexpected error, so the take produced no text\nex_type={0} | ex_message={1}")]
    public void PipelineCrashed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtPipelineCrashed, ex_type, ex_message);
    }

    [Event(EvtTeardownExceptionIgnored,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "site={0} | ex_type={1} | ex_message={2}")]
    public void TeardownExceptionIgnored(string site, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtTeardownExceptionIgnored, site, ex_type, ex_message);
    }

    [Event(EvtTakeDropped,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The take was dropped without transcription, so it produced no text\nreason={0}")]
    public void TakeDropped(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtTakeDropped, reason);
    }

    [Event(EvtDictationNotDelivered,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "The dictation could not be copied to the clipboard, so it was not delivered\nreason={0} | recovery_kept={1}")]
    public void DictationNotDelivered(string reason, bool recovery_kept)
    {
        if (IsEnabled()) WriteEvent(EvtDictationNotDelivered, reason, recovery_kept);
    }
}
