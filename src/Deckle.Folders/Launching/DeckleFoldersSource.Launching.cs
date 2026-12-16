using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtItemLaunched    = 60;
    public const int EvtItemNotLaunched = 61;

    public const int EvtClickSettingUnreadable = 90;

    [Event(EvtClickSettingUnreadable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Windows' click setting could not be read; the file tool opens with a double-click\nreason={0} | error_code={1}")]
    public void ClickSettingUnreadable(string reason, int error_code)
    {
        if (IsEnabled()) WriteEvent(EvtClickSettingUnreadable, reason, error_code);
    }

    [Event(EvtItemLaunched,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "action={0} | extension={1}")]
    public void ItemLaunched(string action, string extension)
    {
        if (IsEnabled()) WriteEvent(EvtItemLaunched, action, extension);
    }

    [Event(EvtItemNotLaunched,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An item could not be handed to Windows; the list goes on\naction={0} | extension={1} | reason={2} | error_code={3}")]
    public void ItemNotLaunched(string action, string extension, string reason, int error_code)
    {
        if (IsEnabled()) WriteEvent(EvtItemNotLaunched, action, extension, reason, error_code);
    }
}
