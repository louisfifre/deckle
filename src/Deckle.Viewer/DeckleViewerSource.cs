using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Viewer;

// Deckle Viewer's provider. What it writes describes the machine: sizes,
// durations, formats and failure kinds. A file's name and folder are the
// person's own data, so no event carries one.
[EventSource(Name = "Deckle-Viewer")]
public sealed class DeckleViewerSource : DeckleEventSource
{
    public static readonly DeckleViewerSource Log = new();

    private DeckleViewerSource() { }

    // IDs are public in the ETW manifest: never reuse one after deleting an event.
    public const int EvtAppStarting = 1;
    public const int EvtPictureShown = 2;
    public const int EvtPictureFailed = 3;
    public const int EvtDoorUnavailable = 4;
    public const int EvtOpenedTiming = 5;

    [Event(EvtAppStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Viewer starting\nversion={0} pid={1}")]
    public void AppStarting(string version, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtAppStarting, version, pid);
    }

    [Event(EvtPictureShown,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A picture is shown\nformat={0} width={1} height={2} full_width={3} full_height={4} door_ms={5}")]
    public void PictureShown(string format, int width, int height, int full_width, int full_height, long door_ms)
    {
        if (IsEnabled()) WriteEvent(EvtPictureShown, format, width, height, full_width, full_height, door_ms);
    }

    [Event(EvtPictureFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A picture could not be shown\nkind={0}")]
    public void PictureFailed(string kind)
    {
        if (IsEnabled()) WriteEvent(EvtPictureFailed, kind);
    }

    [Event(EvtDoorUnavailable,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The kit's door cannot be used; no picture can be read\nstate={0}")]
    public void DoorUnavailable(string state)
    {
        if (IsEnabled()) WriteEvent(EvtDoorUnavailable, state);
    }

    // The opening measured from the process's start to the first frame that
    // holds the picture, cut into its stages.
    [Event(EvtOpenedTiming,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The first picture is on screen\nto_main_ms={0} to_window_ms={1} door_ms={2} to_frame_ms={3}")]
    public void OpenedTiming(long to_main_ms, long to_window_ms, long door_ms, long to_frame_ms)
    {
        if (IsEnabled()) WriteEvent(EvtOpenedTiming, to_main_ms, to_window_ms, door_ms, to_frame_ms);
    }
}
