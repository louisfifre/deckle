using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Anytype.Mcp;

[EventSource(Name = "Deckle-AnytypeMcp")]
public sealed class DeckleAnytypeMcpSource : DeckleEventSource
{
    public static readonly DeckleAnytypeMcpSource Log = new();

    private DeckleAnytypeMcpSource() { }

    private const EventKeywords Lifecycle = (EventKeywords)0x400 | (EventKeywords)Keywords.Lifecycle;
    private const EventKeywords Tool      = (EventKeywords)0x800;

    public const int EvtHostStarted          = 1;
    public const int EvtHostStartedDetail     = 2;
    public const int EvtHostStopped           = 3;
    public const int EvtRequestRejectedDetail = 8;
    public const int EvtRequestRejected       = 9;
    public const int EvtRequestRejectionsEnded = 10;
    public const int EvtHostStartFailed       = 11;
    public const int EvtHostStopFailed        = 12;
    public const int EvtHostProvisioningFailed = 13;
    public const int EvtToolCallCompleted     = 14;
    public const int EvtTokensMinted          = 15;
    public const int EvtTokenVariablesPublished = 16;
    public const int EvtHostInternalLog       = 17;
    public const int EvtHostInternalLogRepeated = 18;
    public const int EvtToolCallStarted       = 19;
    public const int EvtToolCallFailed        = 20;
    public const int EvtHostStartRefused      = 21;
    public const int EvtHostInternalLogCounted = 22;
    public const int EvtTokenVariablesMissing = 23;
    public const int EvtGatewayStarting       = 24;
    public const int EvtGatewayEnded          = 25;
    public const int EvtGatewayStartDeclined  = 26;
    public const int EvtGatewayFaulted        = 27;

    [Event(EvtGatewayStarting,
           Level = EventLevel.Informational,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype gateway is starting")]
    public void GatewayStarting(int pid, string fingerprint, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtGatewayStarting, pid, fingerprint, work_id);
    }

    [Event(EvtGatewayEnded,
           Level = EventLevel.Informational,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype gateway ended")]
    public void GatewayEnded(string outcome, int exit_code, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtGatewayEnded, outcome, exit_code, work_id);
    }

    [Event(EvtGatewayStartDeclined,
           Level = EventLevel.Informational,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype gateway did not start because another one is running")]
    public void GatewayStartDeclined(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtGatewayStartDeclined, reason);
    }

    [Event(EvtGatewayFaulted,
           Level = EventLevel.Error,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype gateway stopped on an error, so assistants cannot reach Anytype until Deckle restarts it\nex_type={0} | ex_message={1} | work_id={2}")]
    public void GatewayFaulted(string ex_type, string ex_message, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtGatewayFaulted, ex_type, PathRedaction.Redact(ex_message), work_id);
    }

    [Event(EvtHostStarted,
           Level = EventLevel.Informational,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The MCP host is listening")]
    public void HostStarted()
    {
        if (IsEnabled()) WriteEvent(EvtHostStarted);
    }

    [Event(EvtHostStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = Lifecycle,
           Message = "url={0}")]
    public void HostStartedDetail(string url)
    {
        if (IsEnabled()) WriteEvent(EvtHostStartedDetail, url);
    }

    [Event(EvtHostStopped,
           Level = EventLevel.Informational,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The MCP host stopped")]
    public void HostStopped()
    {
        if (IsEnabled()) WriteEvent(EvtHostStopped);
    }

    [Event(EvtHostStartFailed,
           Level = EventLevel.Error,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype MCP host could not listen on its port, so assistants cannot reach Anytype\nport={0} | ex_type={1} | ex_message={2}")]
    public void HostStartFailed(int port, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtHostStartFailed, port, ex_type, ex_message);
    }

    [Event(EvtHostStartRefused,
           Level = EventLevel.Warning,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype MCP host refused to start, so assistants cannot reach Anytype\nreason={0}")]
    public void HostStartRefused(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtHostStartRefused, reason);
    }

    [Event(EvtHostStopFailed,
           Level = EventLevel.Warning,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype MCP host did not stop cleanly\nreason={0} | ex_type={1} | ex_message={2}")]
    public void HostStopFailed(string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtHostStopFailed, reason, ex_type, ex_message);
    }

    [Event(EvtHostProvisioningFailed,
           Level = EventLevel.Warning,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Anytype MCP host could not be set up, so assistants cannot reach Anytype\nreason={0} | ex_type={1} | ex_message={2}")]
    public void HostProvisioningFailed(string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtHostProvisioningFailed, reason, ex_type, ex_message);
    }

    [Event(EvtHostInternalLog,
           Level = EventLevel.Warning,
           Keywords = Lifecycle,
           Message = "The web server behind the Anytype MCP host reported a problem\nevent_name={1} | category={0} | log_level={2} | ex_type={3}")]
    public void HostInternalLog(string category, string event_name, string log_level, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtHostInternalLog, category, event_name, log_level, ex_type);
    }

    [Event(EvtHostInternalLogRepeated,
           Level = EventLevel.Verbose,
           Keywords = Lifecycle,
           Message = "category={0} | event_name={1} | occurrences={2} | ex_type={3}")]
    public void HostInternalLogRepeated(string category, string event_name, int occurrences, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtHostInternalLogRepeated, category, event_name, occurrences, ex_type);
    }

    [Event(EvtHostInternalLogCounted,
           Level = EventLevel.Informational,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The MCP host problem kept happening")]
    public void HostInternalLogCounted(string category, string event_name, int occurrences, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtHostInternalLogCounted, category, event_name, occurrences, ex_type);
    }

    [Event(EvtTokensMinted,
           Level = EventLevel.Verbose,
           Keywords = Lifecycle,
           Message = "clients={0} | minted={1}")]
    public void TokensMinted(int clients, int minted)
    {
        if (IsEnabled()) WriteEvent(EvtTokensMinted, clients, minted);
    }

    [Event(EvtTokenVariablesPublished,
           Level = EventLevel.Verbose,
           Keywords = Lifecycle,
           Message = "clients={0} | published={1} | unchanged={2} | missing={3}")]
    public void TokenVariablesPublished(int clients, int published, int unchanged, int missing)
    {
        if (IsEnabled()) WriteEvent(EvtTokenVariablesPublished, clients, published, unchanged, missing);
    }

    [Event(EvtTokenVariablesMissing,
           Level = EventLevel.Warning,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Some assistants have no Anytype token in the vault, so the MCP host refuses them\nclients={0} | missing={1}")]
    public void TokenVariablesMissing(int clients, int missing)
    {
        if (IsEnabled()) WriteEvent(EvtTokenVariablesMissing, clients, missing);
    }

    [Event(EvtRequestRejected,
           Level = EventLevel.Warning,
           Keywords = Lifecycle,
           Message = "The Anytype MCP host refused a request before running it\nreason={0} | status_code={1}")]
    public void RequestRejected(string reason, int status_code)
    {
        if (IsEnabled()) WriteEvent(EvtRequestRejected, reason, status_code);
    }

    [Event(EvtRequestRejectedDetail,
           Level = EventLevel.Verbose,
           Keywords = Lifecycle,
           Message = "reason={0} | status_code={1}")]
    public void RequestRejectedDetail(string reason, int status_code)
    {
        if (IsEnabled()) WriteEvent(EvtRequestRejectedDetail, reason, status_code);
    }

    [Event(EvtRequestRejectionsEnded,
           Level = EventLevel.Informational,
           Keywords = Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "MCP requests are admitted again")]
    public void RequestRejectionsEnded(int rejected)
    {
        if (IsEnabled()) WriteEvent(EvtRequestRejectionsEnded, rejected);
    }

    [Event(EvtToolCallStarted,
           Level = EventLevel.Verbose,
           Keywords = Tool,
           Message = "surface={0} | tool={1} | work_id={2}")]
    public void ToolCallStarted(string surface, string tool, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtToolCallStarted, surface, tool, work_id);
    }

    [Event(EvtToolCallCompleted,
           Level = EventLevel.Informational,
           Keywords = Tool,
           Message = "MCP tool call finished")]
    public void ToolCallCompleted(string surface, string tool, string outcome, string ex_type, double elapsed_ms, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtToolCallCompleted, surface, tool, outcome, ex_type, elapsed_ms, work_id);
    }

    [Event(EvtToolCallFailed,
           Level = EventLevel.Warning,
           Keywords = Tool,
           Message = "An Anytype tool call failed, and the assistant received the error\noutcome={2} | surface={0} | tool={1} | ex_type={3} | status_code={4} | error_code={5} | elapsed_ms={6:F1} | work_id={7}")]
    public void ToolCallFailed(string surface, string tool, string outcome, string ex_type, int status_code, string error_code, double elapsed_ms, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtToolCallFailed, surface, tool, outcome, ex_type, status_code, error_code, elapsed_ms, work_id);
    }
}
