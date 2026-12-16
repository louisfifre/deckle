using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtCaptureDataReadFailed = 100;
    public const int EvtPhotoMarksLoadFailed  = 101;
    public const int EvtPhotoMarksSaveFailed  = 102;
    public const int EvtMarksApplyStarted     = 103;
    public const int EvtMarksApplyEnded       = 104;
    public const int EvtPhotoRenameFailed     = 107;
    public const int EvtMarksApplyFailed      = 126;
    public const int EvtPhotoRenameStarted    = 127;
    public const int EvtPhotoRenameEnded      = 128;
    public const int EvtVideoDurationReadFailed = 129;

    [Event(EvtCaptureDataReadFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "extension={0} | failure={1} | ex_type={2}")]
    public void CaptureDataReadFailed(string extension, string failure, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureDataReadFailed, extension, failure, ex_type);
    }

    [Event(EvtPhotoMarksLoadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The marks of a folder could not be read; its photos show without a mark\nex_type={0}")]
    public void PhotoMarksLoadFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtPhotoMarksLoadFailed, ex_type);
    }

    [Event(EvtPhotoMarksSaveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The marks of a folder could not be saved; they hold until the window closes\nex_type={0}")]
    public void PhotoMarksSaveFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtPhotoMarksSaveFailed, ex_type);
    }

    [Event(EvtMarksApplyStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Applying the marks started")]
    public void MarksApplyStarted(string run_id, int recycles)
    {
        if (IsEnabled()) WriteEvent(EvtMarksApplyStarted, run_id, recycles);
    }

    [Event(EvtMarksApplyEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Applying the marks ended")]
    public void MarksApplyEnded(string run_id, int recycled, int failed, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtMarksApplyEnded, run_id, recycled, failed, elapsed_ms);
    }

    [Event(EvtMarksApplyFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Applying the marks stopped on an unexpected error\nex_type={0}")]
    public void MarksApplyFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtMarksApplyFailed, ex_type);
    }

    [Event(EvtPhotoRenameFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A photo could not be renamed; it keeps its name\nreason={0} | ex_type={1}")]
    public void PhotoRenameFailed(string reason, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtPhotoRenameFailed, reason, ex_type);
    }

    [Event(EvtPhotoRenameStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Renaming photos by date started")]
    public void PhotoRenameStarted(string run_id, int photos)
    {
        if (IsEnabled()) WriteEvent(EvtPhotoRenameStarted, run_id, photos);
    }

    [Event(EvtPhotoRenameEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone | ObservationTags.Summary,
           Message = "Renaming photos by date ended")]
    public void PhotoRenameEnded(string run_id, int renamed, int failed, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtPhotoRenameEnded, run_id, renamed, failed, elapsed_ms);
    }

    [Event(EvtVideoDurationReadFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "extension={0} | ex_type={1}")]
    public void VideoDurationReadFailed(string extension, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtVideoDurationReadFailed, extension, ex_type);
    }
}
