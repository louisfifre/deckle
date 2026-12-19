using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtPreviewNotDrawn = 66;

    [Event(EvtPreviewNotDrawn,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A file's preview could not be drawn; its tile keeps its type icon\nkind={0} | reason={1} | ex_type={2} | hresult={3}")]
    public void PreviewNotDrawn(string kind, string reason, string ex_type, int hresult)
    {
        if (IsEnabled()) WriteEvent(EvtPreviewNotDrawn, kind, reason, ex_type, hresult);
    }
}
