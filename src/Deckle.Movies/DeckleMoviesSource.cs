using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Movies;

[EventSource(Name = "Deckle-Movies")]
public sealed class DeckleMoviesSource : DeckleEventSource
{
    public static readonly DeckleMoviesSource Log = new();

    private DeckleMoviesSource() { }

    // Event ids are public in the ETW manifest: never reuse one, a consumer may need it to decode a dump.
    public const int EvtFilmFoldersLoadFailed = 1;
    public const int EvtFilmFoldersSaveFailed = 2;
    public const int EvtFilmFolderAdded       = 3;
    public const int EvtFilmFolderRemoved     = 4;
    public const int EvtFilmsListed           = 5;
    public const int EvtFilmReadFailed        = 6;
    public const int EvtPlaybackCoreMissing   = 7;
    public const int EvtFilmListingFailed     = 8;

    [Event(EvtFilmFoldersLoadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The film folders could not be read; Deckle Movies starts with none\nex_type={0}")]
    public void FilmFoldersLoadFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtFilmFoldersLoadFailed, ex_type);
    }

    [Event(EvtFilmFoldersSaveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The film folders could not be saved; the change holds until the window closes\nex_type={0}")]
    public void FilmFoldersSaveFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtFilmFoldersSaveFailed, ex_type);
    }

    [Event(EvtFilmFolderAdded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder was added to Deckle Movies")]
    public void FilmFolderAdded(int folder_count)
    {
        if (IsEnabled()) WriteEvent(EvtFilmFolderAdded, folder_count);
    }

    [Event(EvtFilmFolderRemoved,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder was removed from Deckle Movies")]
    public void FilmFolderRemoved(int folder_count)
    {
        if (IsEnabled()) WriteEvent(EvtFilmFolderRemoved, folder_count);
    }

    [Event(EvtFilmsListed,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Films were listed")]
    public void FilmsListed(string scope, long folder_count, long film_count, long unreadable_count,
        long unreachable_folder_count, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtFilmsListed, scope, folder_count, film_count, unreadable_count,
            unreachable_folder_count, elapsed_ms);
    }

    [Event(EvtFilmReadFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "kind={0}")]
    public void FilmReadFailed(string kind)
    {
        if (IsEnabled()) WriteEvent(EvtFilmReadFailed, kind);
    }

    [Event(EvtPlaybackCoreMissing,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The playback core could not be loaded; every film reads as unreadable\nex_type={0}")]
    public void PlaybackCoreMissing(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtPlaybackCoreMissing, ex_type);
    }

    [Event(EvtFilmListingFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The films could not be listed\nscope={0} | ex_type={1}")]
    public void FilmListingFailed(string scope, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtFilmListingFailed, scope, ex_type);
    }
}
