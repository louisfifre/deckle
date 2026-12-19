using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-Cancellation")]
public sealed class DeckleCancellationSource : DeckleEventSource
{
    public static readonly DeckleCancellationSource Log = new();

    private DeckleCancellationSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtOperationCancelled = 1;

    [Event(EvtOperationCancelled,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "operation cancelled")]
    public void OperationCancelled(string operation, string reason, int age_ms)
    {
        if (!IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtOperationCancelled, operation, reason, age_ms);
    }

    public const int EvtOperationCancelledDetail = 2;

    [Event(EvtOperationCancelledDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "operation={0} | reason={1} | age_ms={2}")]
    public void OperationCancelledDetail(string operation, string reason, int age_ms)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtOperationCancelledDetail, operation, reason, age_ms);
    }
}

public static class CancelledOperations
{
    public const string WhispTranscribe = "whisp-transcribe";

    public const string FileTranscriptionBatch = "file-transcription-batch";

    public const string VisionCapture = "vision-capture";

    public const string LlmRewrite = "llm-rewrite";

    public const string LlmModels = "llm-models";

    public const string AmbientPipeline = "ambient-pipeline";

    public const string AnytypeReconcile = "anytype-reconcile";

    public const string AnytypeReconcileLease = "anytype-reconcile-lease";

    public const string AnytypeSupervise = "anytype-supervise";

    public const string McpToolCall = "mcp-tool-call";

    public const string McpHostDrain = "mcp-host-drain";
}

public static class CancellationReasons
{
    public const string User = "user";

    public const string Timeout = "timeout";

    public const string Shutdown = "shutdown";

    public const string Hotkey = "hotkey";

    public const string EngineRestart = "engine-restart";

    public const string Upstream = "upstream";

    public const string Superseded = "superseded";
}
