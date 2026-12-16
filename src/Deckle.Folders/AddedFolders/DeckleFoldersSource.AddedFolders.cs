using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtFolderRemoved          = 70;
    public const int EvtFolderRemovedDetail    = 71;
    public const int EvtAddedFolderUnreachable = 72;
    public const int EvtFolderGroupAdded          = 73;
    public const int EvtFolderGroupAddedDetail    = 74;
    public const int EvtFolderGroupRenamed        = 75;
    public const int EvtFolderGroupRemoved        = 76;
    public const int EvtFolderGroupRemovedDetail  = 77;
    public const int EvtFolderMovedToGroup        = 78;
    public const int EvtFolderMovedToGroupDetail  = 79;

    [Event(EvtFolderRemoved,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder was removed from Deckle Folders; nothing on the disk changed")]
    public void FolderRemoved()
    {
        if (IsEnabled()) WriteEvent(EvtFolderRemoved);
    }

    [Event(EvtFolderRemovedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "folders={0}")]
    public void FolderRemovedDetail(int folders)
    {
        if (IsEnabled()) WriteEvent(EvtFolderRemovedDetail, folders);
    }

    [Event(EvtAddedFolderUnreachable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An added folder could not be reached; the window shows it as missing\nreason={0}")]
    public void AddedFolderUnreachable(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtAddedFolderUnreachable, reason);
    }

    [Event(EvtFolderGroupAdded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder group was added in Deckle Folders")]
    public void FolderGroupAdded()
    {
        if (IsEnabled()) WriteEvent(EvtFolderGroupAdded);
    }

    [Event(EvtFolderGroupAddedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "groups={0}")]
    public void FolderGroupAddedDetail(int groups)
    {
        if (IsEnabled()) WriteEvent(EvtFolderGroupAddedDetail, groups);
    }

    [Event(EvtFolderGroupRenamed,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder group was renamed in Deckle Folders")]
    public void FolderGroupRenamed()
    {
        if (IsEnabled()) WriteEvent(EvtFolderGroupRenamed);
    }

    [Event(EvtFolderGroupRemoved,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder group was removed from Deckle Folders; its folders stay added, in no group")]
    public void FolderGroupRemoved()
    {
        if (IsEnabled()) WriteEvent(EvtFolderGroupRemoved);
    }

    [Event(EvtFolderGroupRemovedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "groups={0} | folders_released={1}")]
    public void FolderGroupRemovedDetail(int groups, int folders_released)
    {
        if (IsEnabled()) WriteEvent(EvtFolderGroupRemovedDetail, groups, folders_released);
    }

    [Event(EvtFolderMovedToGroup,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An added folder was moved to another place in the pane")]
    public void FolderMovedToGroup()
    {
        if (IsEnabled()) WriteEvent(EvtFolderMovedToGroup);
    }

    [Event(EvtFolderMovedToGroupDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "in_group={0} | folders_in_place={1}")]
    public void FolderMovedToGroupDetail(bool in_group, int folders_in_place)
    {
        if (IsEnabled()) WriteEvent(EvtFolderMovedToGroupDetail, in_group, folders_in_place);
    }
}
