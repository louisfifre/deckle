using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtItemsRecycled = 62;

    [Event(EvtItemsRecycled,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "items={0} | recycled={1} | stayed={2} | deleted_for_good={3} | elapsed_ms={4}")]
    public void ItemsRecycled(int items, int recycled, int stayed, int deleted_for_good, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtItemsRecycled, items, recycled, stayed, deleted_for_good, elapsed_ms);
    }
}
