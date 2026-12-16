using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Vision;

public sealed partial class DeckleVisionSource
{
    [Event(EvtInterfaceCaptureStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Interface capture started")]
    public void InterfaceCaptureStarted(string work_id, string folder)
    {
        if (IsEnabled()) WriteEvent(EvtInterfaceCaptureStarted, work_id, folder);
    }

    [Event(EvtInterfaceWindowCaptured,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "A window was captured to an image")]
    public void InterfaceWindowCaptured(string work_id, string path, int width, int height, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtInterfaceWindowCaptured, work_id, path, width, height, duration_ms);
    }

    [Event(EvtInterfaceWindowCaptureFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A window could not be captured, and the interface capture went on\nwork_id={0} | name={1} | step={2} | ex_type={3} | ex_message={4}")]
    public void InterfaceWindowCaptureFailed(string work_id, string name, string step, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtInterfaceWindowCaptureFailed, work_id, name, step, ex_type, ex_message);
    }

    [Event(EvtInterfaceCaptureStopped,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "The interface capture stopped before its end\nwork_id={0} | step={1} | ex_type={2} | ex_message={3}")]
    public void InterfaceCaptureStopped(string work_id, string step, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtInterfaceCaptureStopped, work_id, step, ex_type, ex_message);
    }

    [Event(EvtInterfaceCaptureCompleted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Interface capture ended")]
    public void InterfaceCaptureCompleted(string work_id, string outcome, int captured, int failed, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtInterfaceCaptureCompleted, work_id, outcome, captured, failed, duration_ms);
    }
}
