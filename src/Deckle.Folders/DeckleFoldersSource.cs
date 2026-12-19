using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

[EventSource(Name = "Deckle-Folders")]
public sealed partial class DeckleFoldersSource : DeckleEventSource
{
    public static readonly DeckleFoldersSource Log = new();

    private DeckleFoldersSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtAddedFoldersLoadFailed = 1;
    public const int EvtAddedFoldersSaveFailed = 2;
    public const int EvtFolderAdded            = 3;
    public const int EvtFolderAddedDetail      = 4;
    public const int EvtFolderListed           = 5;
    public const int EvtFolderListingFailed    = 6;
    public const int EvtToolShown              = 7;
    public const int EvtToolFailed             = 8;

    public const int EvtSizeScanStarted        = 30;
    public const int EvtSizeScanEnded          = 31;
    public const int EvtSizeScanPartial        = 32;
    public const int EvtSizeScanFailed         = 33;

    public const int EvtFolderIconChanged       = 50;
    public const int EvtFolderIconChangedDetail = 51;

    [Event(EvtAddedFoldersLoadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The added folders could not be read; Deckle Folders starts with none\nex_type={0}")]
    public void AddedFoldersLoadFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtAddedFoldersLoadFailed, ex_type);
    }

    [Event(EvtAddedFoldersSaveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The added folders could not be saved; the change holds until the window closes\nex_type={0}")]
    public void AddedFoldersSaveFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtAddedFoldersSaveFailed, ex_type);
    }

    [Event(EvtFolderAdded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder was added to Deckle Folders")]
    public void FolderAdded()
    {
        if (IsEnabled()) WriteEvent(EvtFolderAdded);
    }

    [Event(EvtFolderAddedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "folders={0} | icon={1}",
           Version = 1)]
    public void FolderAddedDetail(int folders, string icon)
    {
        if (IsEnabled()) WriteEvent(EvtFolderAddedDetail, folders, icon);
    }

    [Event(EvtFolderIconChanged,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An added folder's icon was changed")]
    public void FolderIconChanged()
    {
        if (IsEnabled()) WriteEvent(EvtFolderIconChanged);
    }

    [Event(EvtFolderIconChangedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "icon={0} | tint={1} | background={2}")]
    public void FolderIconChangedDetail(string icon, string tint, bool background)
    {
        if (IsEnabled()) WriteEvent(EvtFolderIconChangedDetail, icon, tint, background);
    }

    [Event(EvtFolderListed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "entries={0} | elapsed_ms={1}")]
    public void FolderListed(long entries, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtFolderListed, entries, elapsed_ms);
    }

    [Event(EvtFolderListingFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A folder could not be listed; the tool shows it as unreadable\nreason={0}")]
    public void FolderListingFailed(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtFolderListingFailed, reason);
    }

    [Event(EvtToolShown,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "tool={0} | elapsed_ms={1}")]
    public void ToolShown(string tool, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtToolShown, tool, elapsed_ms);
    }

    [Event(EvtToolFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A tool failed to show the folder; the window goes on without it\ntool={0} | ex_type={1}")]
    public void ToolFailed(string tool, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtToolFailed, tool, ex_type);
    }

    [Event(EvtSizeScanStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "A size analysis started")]
    public void SizeScanStarted(long scan_id, long workers)
    {
        if (IsEnabled()) WriteEvent(EvtSizeScanStarted, scan_id, workers);
    }

    [Event(EvtSizeScanEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "A size analysis ended")]
    public void SizeScanEnded(long scan_id, string outcome, long folders, long files,
        long unreadable_folders, long links_skipped, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtSizeScanEnded, scan_id, outcome, folders, files,
            unreadable_folders, links_skipped, elapsed_ms);
    }

    [Event(EvtSizeScanPartial,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Some folders could not be read; the sizes leave them out\nscan_id={0} | unreadable_folders={1}")]
    public void SizeScanPartial(long scan_id, long unreadable_folders)
    {
        if (IsEnabled()) WriteEvent(EvtSizeScanPartial, scan_id, unreadable_folders);
    }

    [Event(EvtSizeScanFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A size analysis stopped on an unexpected error\nscan_id={0} | ex_type={1}")]
    public void SizeScanFailed(long scan_id, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtSizeScanFailed, scan_id, ex_type);
    }
}
