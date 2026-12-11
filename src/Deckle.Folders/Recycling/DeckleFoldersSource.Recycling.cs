using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtRecycleRefused     = 105;
    public const int EvtItemDeletedForGood = 106;

    [Event(EvtRecycleRefused,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "An item stayed in its folder because the Recycle Bin could not take it\nreason={0} | hresult={1}")]
    public void RecycleRefused(string reason, int hresult)
    {
        if (IsEnabled()) WriteEvent(EvtRecycleRefused, reason, hresult);
    }

    [Event(EvtItemDeletedForGood,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "An item was deleted for good instead of going to the Recycle Bin\nextension={0}")]
    public void ItemDeletedForGood(string extension)
    {
        if (IsEnabled()) WriteEvent(EvtItemDeletedForGood, extension);
    }
}
