using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtDropHadNoFolder = 140;

    [Event(EvtDropHadNoFolder,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "items={0}")]
    public void DropHadNoFolder(int items)
    {
        if (IsEnabled()) WriteEvent(EvtDropHadNoFolder, items);
    }
}
