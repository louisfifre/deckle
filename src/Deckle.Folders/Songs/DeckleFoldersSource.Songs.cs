using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed partial class DeckleFoldersSource
{
    public const int EvtSongReadFailed = 170;

    [Event(EvtSongReadFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "extension={0} | ex_type={1}")]
    public void SongReadFailed(string extension, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtSongReadFailed, extension, ex_type);
    }
}
