using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Lighting.Ambient;

public sealed partial class DeckleAmbientSource
{
    [Event(EvtPreviewScanStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient preview scan starting")]
    public void PreviewScanStarting(string work_id, int capture_hz)
    {
        if (IsEnabled()) WriteEvent(EvtPreviewScanStarting, work_id, capture_hz);
    }

    [Event(EvtPreviewScanStartFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient preview could not capture the display, it shows the display's outline only\nwork_id={0} | ex_type={1} | ex_message={2}")]
    public void PreviewScanStartFailed(string work_id, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtPreviewScanStartFailed, work_id, ex_type, ex_message);
    }

    [Event(EvtPreviewScanStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient preview scan stopped")]
    public void PreviewScanStopped(
        string work_id, string reason, string outcome, double duration_s,
        long frames, long first_frame_ms, string ex_type, string ex_message)
    {
        if (IsEnabled())
            WriteEvent(EvtPreviewScanStopped, work_id, reason, outcome, duration_s, frames, first_frame_ms, ex_type, ex_message);
    }

    [Event(EvtPreviewScanSkipped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient preview scan skipped, Ambient lighting holds the display")]
    public void PreviewScanSkipped(string state)
    {
        if (IsEnabled()) WriteEvent(EvtPreviewScanSkipped, state);
    }
}

public static class AmbientPreviewScanEndReasons
{
    public const string Closed = "closed";

    public const string EngineStarting = "engine_starting";

    public const string CaptureLost = "capture_lost";

    public const string SettingsChanged = "settings_changed";
}
