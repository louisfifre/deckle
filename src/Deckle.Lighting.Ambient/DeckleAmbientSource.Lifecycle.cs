using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Lighting.Ambient;

public sealed partial class DeckleAmbientSource
{
    [Event(EvtPipelineStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient lighting starting")]
    public void PipelineStarting(string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtPipelineStarting, work_id);
    }

    [Event(EvtPipelineStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Version = 1,
           Message = "Ambient lighting started")]
    public void PipelineStarted(
        string work_id, string output, string shape, int lights, int push_hz, string hdr,
        long startup_ms, long first_frame_ms)
    {
        if (IsEnabled())
            WriteEvent(EvtPipelineStarted, work_id, output, shape, lights, push_hz, hdr, startup_ms, first_frame_ms);
    }

    [Event(EvtPipelineStartDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "work_id={0} | source={1} | sampler_grid={2}x{3}")]
    public void PipelineStartDetail(string work_id, string source, int grid_cols, int grid_rows)
    {
        if (!IsAmbientDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtPipelineStartDetail, work_id, source, grid_cols, grid_rows);
    }

    [Event(EvtPipelineStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient lighting failed to start\nwork_id={0} | reason={1} | ex_type={2} | ex_message={3}")]
    public void PipelineStartFailed(string work_id, string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtPipelineStartFailed, work_id, reason, ex_type, ex_message);
    }

    [Event(EvtPipelineStartCancelled,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient lighting start cancelled")]
    public void PipelineStartCancelled(string work_id, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtPipelineStartCancelled, work_id, elapsed_ms);
    }

    [Event(EvtPipelineStopping,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient lighting stopping")]
    public void PipelineStopping(string work_id, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtPipelineStopping, work_id, reason);
    }

    [Event(EvtPipelineStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient lighting stopped")]
    public void PipelineStopped(
        string work_id, string reason, string outcome, double duration_s,
        long pushed, long dropped, string ex_type, string ex_message)
    {
        if (IsEnabled())
            WriteEvent(EvtPipelineStopped, work_id, reason, outcome, duration_s, pushed, dropped, ex_type, ex_message);
    }

    [Event(EvtPipelineIncidentAbandoned,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Ambient lighting stopped with an incident still open")]
    public void PipelineIncidentAbandoned(string work_id, string incident, int failures, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtPipelineIncidentAbandoned, work_id, incident, failures, duration_ms);
    }

    [Event(EvtPipelineAbortIgnoredDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "reason={0} | why={1}")]
    public void PipelineAbortIgnoredDetail(string reason, string why)
    {
        if (!IsAmbientDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtPipelineAbortIgnoredDetail, reason, why);
    }
    [Event(EvtResourceReleaseFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)(Keywords.Lifecycle | Keywords.Resource),
           Message = "An Ambient lighting resource could not be released\ncomponent={0} | ex_type={1} | ex_message={2}")]
    public void ResourceReleaseFailed(string component, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtResourceReleaseFailed, component, ex_type, ex_message);
    }

    [Event(EvtPipelineStepFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "step={0} | ex_type={1} | ex_message={2}")]
    public void PipelineStepFailedDetail(string step, string ex_type, string ex_message)
    {
        if (!IsAmbientDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtPipelineStepFailedDetail, step, ex_type, ex_message);
    }

    [Event(EvtPipelineRestartDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "settings={0}")]
    public void PipelineRestartDetail(string settings)
    {
        if (!IsAmbientDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtPipelineRestartDetail, settings);
    }
}

public static class AmbientIncidentKinds
{
    public const string PushFailures = "push_failures";

    public const string FrameProcessing = "frame_processing";
}