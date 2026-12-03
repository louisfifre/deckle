using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

// Small failures the window used to swallow and now says. EventIds 140-144
// are this block's. A line carries counts and kinds, never a name or a path.
public sealed partial class DeckleFoldersSource
{
    public const int EvtDropHadNoFolder = 140;

    // Something was dropped on the empty state and none of it was a folder;
    // the empty state says only folders can be added.
    [Event(EvtDropHadNoFolder,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "items={0}")]
    public void DropHadNoFolder(int items)
    {
        if (IsEnabled()) WriteEvent(EvtDropHadNoFolder, items);
    }
}
