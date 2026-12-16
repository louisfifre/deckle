using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtFileTranscriptionBatchStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "File transcription batch started")]
    public void FileTranscriptionBatchStarted(string work_id, int files)
    {
        if (IsEnabled()) WriteEvent(EvtFileTranscriptionBatchStarted, work_id, files);
    }

    [Event(EvtFileTranscriptionBatchStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "files={0} | prepared_capacity={1}")]
    public void FileTranscriptionBatchStartedDetail(int files, int prepared_capacity)
    {
        if (!IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtFileTranscriptionBatchStartedDetail, files, prepared_capacity);
    }

    [Event(EvtFileTranscriptionBatchCompleted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "File transcription batch completed")]
    public void FileTranscriptionBatchCompleted(string work_id, int files, string outcome)
    {
        if (IsEnabled()) WriteEvent(EvtFileTranscriptionBatchCompleted, work_id, files, outcome);
    }

    [Event(EvtFileTranscriptionBatchAborted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "File transcription batch ended early")]
    public void FileTranscriptionBatchAborted(string work_id, string outcome, int files, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtFileTranscriptionBatchAborted, work_id, outcome, files, ex_type, ex_message);
    }

    [Event(EvtFileTranscriptionStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "File transcription started")]
    public void FileTranscriptionStarted()
    {
        if (IsEnabled()) WriteEvent(EvtFileTranscriptionStarted);
    }

    [Event(EvtFileTranscriptionStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0} | files={1} | path={2} | bytes={3}")]
    public void FileTranscriptionStartedDetail(int index, int files, string path, long bytes)
    {
        if (!IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtFileTranscriptionStartedDetail, index, files, path, bytes);
    }

    [Event(EvtFileTranscriptionFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A file could not be transcribed\nindex={0} | files={1} | reason={2} | ex_type={3} | ex_message={4}")]
    public void FileTranscriptionFailed(int index, int files, string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtFileTranscriptionFailed, index, files, reason, ex_type, ex_message);
    }

    [Event(EvtFileTranscriptionEmpty,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A file had no audio to transcribe\nindex={0} | files={1}")]
    public void FileTranscriptionEmpty(int index, int files)
    {
        if (IsEnabled()) WriteEvent(EvtFileTranscriptionEmpty, index, files);
    }

    [Event(EvtFileTranscriptionEmptyDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0} | file={1}")]
    public void FileTranscriptionEmptyDetail(int index, string file)
    {
        if (!IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtFileTranscriptionEmptyDetail, index, file);
    }

    [Event(EvtFileQueueChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "action={0} | files={1} | queued_files={2}")]
    public void FileQueueChanged(string action, int files, int queued_files)
    {
        if (!IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtFileQueueChanged, action, files, queued_files);
    }

    [Event(EvtFileTranscriptionSaved,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "The transcript was saved to a file")]
    public void FileTranscriptionSaved()
    {
        if (!IsTakeDetailEnabled((EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtFileTranscriptionSaved);
    }

    [Event(EvtFileTranscriptionSavedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "path={0} | chars={1}")]
    public void FileTranscriptionSavedDetail(string path, int chars)
    {
        if (!IsTakeDetailEnabled((EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtFileTranscriptionSavedDetail, path, chars);
    }

    [Event(EvtFileDecodeFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The audio file could not be decoded\nstatus={0} | ex_type={1} | ex_message={2}")]
    public void FileDecodeFailed(string status, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtFileDecodeFailed, status, ex_type, ex_message);
    }

    [Event(EvtFileDecodeFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "file={0}")]
    public void FileDecodeFailedDetail(string file)
    {
        if (!IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtFileDecodeFailedDetail, file);
    }

    [Event(EvtFileTranscriptionWriteFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Saving the transcript to a file failed\nex_type={0} | ex_message={1}")]
    public void FileTranscriptionWriteFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtFileTranscriptionWriteFailed, ex_type, ex_message);
    }
}
