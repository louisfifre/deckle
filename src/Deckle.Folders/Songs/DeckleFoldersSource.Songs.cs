using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders;

// The Details pane's events. EventIds 170-179 belong to it. An event here
// carries extensions and error types, never a name, a path or a value read
// from a file.
public sealed partial class DeckleFoldersSource
{
    public const int EvtSongReadFailed = 170;

    // One song whose tags could not be read: the pane shows it without its
    // Song group. Verbose, because a folder of damaged files would otherwise
    // write one warning per file.
    [Event(EvtSongReadFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "extension={0} | ex_type={1}")]
    public void SongReadFailed(string extension, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtSongReadFailed, extension, ex_type);
    }
}
