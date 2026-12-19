using System.Globalization;
using System.Diagnostics.Tracing;
using System.Text;
using Deckle.Diagnostics;

namespace Deckle.Hosting;

public static class DiagnosticsHost
{
    private const string FlushFailureFileName = "flush-failed.txt";

    private static DispatchEventListener? _dispatch;
    private static string? _diagnosticsDirectory;

    public static DispatchEventListener Dispatch => _dispatch ??= new DispatchEventListener();

    public static void InitializeLocalSinks(string diagnosticsDirectory, IReadOnlySet<string> crashCompanions)
    {
        if (_dispatch is not null) return;

        _diagnosticsDirectory = diagnosticsDirectory;

        var dispatch = Dispatch;

        dispatch.AddSink(new JsonlSink(
            filePath:  Path.Combine(diagnosticsDirectory, "setup.jsonl"),
            kindLabel: "setup",
            predicate: static e => e.Kind == ObservationKind.Operational
                                && e.Provider == "Deckle-Setup",
            schema:    JsonlSchema.SelfDescribing,
            rotation:  new JsonlRotationPolicy(maxLines: 5000, maxArchives: 3)));

        dispatch.AddSink(new JsonlSink(
            filePath:  Path.Combine(diagnosticsDirectory, DiagnosticsFiles.Log),
            kindLabel: "log",
            predicate: e => e.Kind == ObservationKind.Operational
                && (e.Level <= EventLevel.Warning
                || e.Milestone
                || e.Summary
                || crashCompanions.Contains(e.EventName)),
            schema:    JsonlSchema.SelfDescribing,
            rotation:  new JsonlRotationPolicy(maxLines: 4000, maxArchives: 20)));
    }

    public static void CompleteBoot() => _dispatch?.CompleteBoot();

    public static bool Flush(TimeSpan timeout)
    {
        if (_dispatch is null) return true;

        IReadOnlyList<SinkFlushFailure> failures = _dispatch.FlushSinks(timeout);
        if (failures.Count == 0) return true;

        RecordFlushFailure(failures, timeout);
        return false;
    }

    private static void RecordFlushFailure(IReadOnlyList<SinkFlushFailure> failures, TimeSpan timeout)
    {
        string? directory = _diagnosticsDirectory;
        if (directory is null) return;

        try
        {
            var text = new StringBuilder();
            text.Append(DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture))
                .Append(" session=").Append(DeckleEventSource.SessionId)
                .Append(" timeout_ms=").Append(((int)timeout.TotalMilliseconds).ToString(CultureInfo.InvariantCulture))
                .AppendLine();
            foreach (SinkFlushFailure failure in failures)
            {
                text.Append("  ").Append(failure.Sink).Append(": ")
                    .AppendLine(failure.Error is null
                        ? "timed out with entries still queued"
                        : $"{ExceptionTypeName.Of(failure.Error)}: {failure.Error.Message}");
            }
            File.AppendAllText(Path.Combine(directory, FlushFailureFileName), text.ToString());
        }
        catch
        {
        }
    }
}
