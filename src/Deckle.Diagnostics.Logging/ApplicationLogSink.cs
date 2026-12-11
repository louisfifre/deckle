using Deckle.Diagnostics;

namespace Deckle.Diagnostics.Logging;

public sealed class ApplicationLogSink : IFlushableLogSink
{
    private readonly JsonlSink _sink;
    private readonly Func<bool> _isEnabled;
    private readonly Func<EventEntry, bool> _recordingFilter;

    public ApplicationLogSink(
        string diagnosticsDirectory,
        Func<bool>? isEnabled = null,
        Func<EventEntry, bool>? recordingFilter = null,
        Func<int?>? maxArchives = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(diagnosticsDirectory);
        maxArchives ??= static () => TraceRetentionPolicy.MaxArchives(developerMode: false);

        _isEnabled = isEnabled
            ?? (static () => LoggingSettingsService.Instance.Current.ApplicationLogToDisk);
        _recordingFilter = recordingFilter ?? (static _ => true);
        _sink = new JsonlSink(
            filePath: Path.Combine(diagnosticsDirectory, DiagnosticsFiles.Trace),
            kindLabel: "log",
            predicate: static _ => true,
            schema: JsonlSchema.SelfDescribing,
            rotation: new JsonlRotationPolicy(TraceRetentionPolicy.LinesPerFile, maxArchives));
    }

    public bool Wants(EventEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Kind != ObservationKind.Operational) return false;

        return _isEnabled() && _recordingFilter(entry);
    }

    public void Write(EventEntry entry) => _sink.Write(entry);

    public void Flush() => _sink.Flush();

    public bool TryFlush(TimeSpan timeout) => _sink.TryFlush(timeout);

    public void Dispose() => _sink.Dispose();
}
