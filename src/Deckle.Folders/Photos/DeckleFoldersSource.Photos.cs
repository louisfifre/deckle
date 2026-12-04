using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

// The photo tool's events, in their own half of Deckle Folders' provider so each
// tool keeps its events beside its code. EventIds 100-199 belong to Photos.
//
// Privacy (spec, Behaviours): no photo and no photo metadata leaves the
// machine, and the log is a record that travels. An event here carries
// counts, extensions, reasons and error types, never a name, a path or a value
// read inside a photo.
public sealed partial class DeckleFoldersSource
{
    public const int EvtCaptureDataReadFailed = 100;
    public const int EvtPhotoMarksLoadFailed  = 101;
    public const int EvtPhotoMarksSaveFailed  = 102;
    public const int EvtMarksApplyStarted     = 103;
    public const int EvtMarksApplyEnded       = 104;
    // 105 and 106 were born here as the Recycle Bin's events; the bin now
    // serves every tool, and its events keep their numbers in
    // Recycling/DeckleFoldersSource.Recycling.cs.
    public const int EvtPhotoRenameFailed     = 107;
    // 108 and 109 were darktable's, opened from the photo tool until Louis
    // took that command out (2026-12-02): retired, never reused.
    // 110-125 are the descriptions' (DeckleFoldersSource.PhotoDescriptions.cs).
    public const int EvtMarksApplyFailed      = 126;
    public const int EvtPhotoRenameStarted    = 127;
    public const int EvtPhotoRenameEnded      = 128;
    public const int EvtVideoDurationReadFailed = 129;

    // One photo whose capture data could not be read: the panel shows the
    // photo without its "Prise de vue" rows. Verbose, because a folder of a
    // format the parser does not know would otherwise write one warning per
    // file.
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

    // Start and end of one application of the marks, paired by run_id.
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

    // An unexpected exception ended an application of the marks; the view said
    // so and read the folder again.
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

    // Start and end of one renaming of photos by their date taken, paired by
    // run_id.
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

    // One video whose length Windows could not read: its tile shows no length.
    // Verbose, like the capture data, since a folder of a container Windows has
    // no reader for would otherwise write one warning per file.
    [Event(EvtVideoDurationReadFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "extension={0} | ex_type={1}")]
    public void VideoDurationReadFailed(string extension, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtVideoDurationReadFailed, extension, ex_type);
    }
}
