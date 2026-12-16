using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Anytype.Gateway;

internal static class GatewayDiagnostics
{
    public const string FileName = "gateway.jsonl";

    private static DispatchEventListener? _dispatch;

    public static void Initialize(string diagnosticsDirectory)
    {
        if (_dispatch is not null) return;

        Directory.CreateDirectory(diagnosticsDirectory);
        var dispatch = new DispatchEventListener();
        dispatch.AddSink(new JsonlSink(
            filePath:  Path.Combine(diagnosticsDirectory, FileName),
            kindLabel: "log",
            predicate: static e => e.Kind == ObservationKind.Operational
                && (e.Level <= EventLevel.Warning || e.Milestone),
            schema:    JsonlSchema.SelfDescribing,
            rotation:  new JsonlRotationPolicy(maxLines: 4000, maxArchives: 5)),
            replayBoot: true);
        dispatch.CompleteBoot();
        _dispatch = dispatch;
    }

    public static void Flush() => _dispatch?.FlushSinks(TimeSpan.FromSeconds(2));
}
