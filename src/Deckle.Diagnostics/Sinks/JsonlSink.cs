using System.Globalization;

namespace Deckle.Diagnostics;

public sealed class JsonlSink : IFlushableLogSink
{
    private const int DefaultQueueCapacity = 1024;
    private const string CompressedSuffix = ".gz";

    private readonly string _filePath;
    private readonly Func<EventEntry, bool> _predicate;
    private readonly string _kindLabel;
    private readonly JsonlSchema _schema;
    private readonly JsonlRotationPolicy? _rotation;
    private readonly JsonlLineSerializer _serializer = new();
    private readonly BoundedWriteQueue<EventEntry> _queue;

    private FileStream? _stream;
    private long _linesWritten;

    private long _nextRollAttemptAt;

    private int _maintenanceFailures;

    public JsonlSink(
        string filePath,
        string kindLabel,
        Func<EventEntry, bool> predicate,
        JsonlSchema schema = JsonlSchema.PayloadOnly,
        JsonlRotationPolicy? rotation = null,
        int queueCapacity = DefaultQueueCapacity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(kindLabel);

        _filePath = filePath;
        _kindLabel = kindLabel;
        _predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));
        _schema = schema;
        _rotation = rotation;

        string? parent = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        if (_rotation is not null)
        {
            PruneArchives(onWorker: false);
            _linesWritten = CountLines(_filePath, out Exception? countError);
            if (countError is not null)
                ReportMaintenanceFailure("count_lines", countError, onWorker: false);
        }

        string sinkName = Path.GetFileName(_filePath);
        _queue = new BoundedWriteQueue<EventEntry>(
            queueCapacity,
            write: WriteOnWorker,
            flush: FlushOnWorker,
            close: CloseOnWorker,
            onFault: ex => DeckleDiagnosticsSource.Log.SinkFaulted(
                sinkName, ExceptionTypeName.Of(ex), ex.Message),
            onRecovered: failures => DeckleDiagnosticsSource.Log.SinkRecovered(
                sinkName, failures),
            dropWhenFull: true,
            onDropped: lost => DeckleDiagnosticsSource.Log.LinesLost(
                sinkName, lost));
    }

    public bool Wants(EventEntry entry) => _predicate(entry);

    public void Write(EventEntry entry) => _queue.Enqueue(entry);

    public void Flush() => _queue.Flush();

    public bool TryFlush(TimeSpan timeout) => _queue.TryFlush(timeout);

    public void Dispose() => _queue.Dispose();

    private async ValueTask WriteOnWorker(EventEntry entry)
    {
        try
        {
            if (_rotation is not null
                && _linesWritten >= _rotation.MaxLines
                && _linesWritten >= _nextRollAttemptAt)
                RollFiles();

            FileStream stream = EnsureStream();
            ReadOnlyMemory<byte> line = _serializer.Serialize(entry, _kindLabel, _schema);
            await stream.WriteAsync(line).ConfigureAwait(false);
            await stream.FlushAsync().ConfigureAwait(false);
            _linesWritten++;
        }
        catch
        {
            CloseOnWorker();
            throw;
        }
    }

    private FileStream EnsureStream()
    {
        return _stream ??= JsonlAppendStream.Open(_filePath);
    }

    private ValueTask FlushOnWorker() => _stream is null
        ? ValueTask.CompletedTask
        : new ValueTask(_stream.FlushAsync());

    private void CloseOnWorker()
    {
        _stream?.Dispose();
        _stream = null;
    }

    private void RollFiles()
    {
        JsonlRotationPolicy? rotation = _rotation;
        if (rotation is null) return;

        CloseOnWorker();
        try
        {
            string archiveDirectory = ArchiveDirectory();
            Directory.CreateDirectory(archiveDirectory);

            string fileName = Path.GetFileName(_filePath);
            int next = NextGeneration(archiveDirectory, fileName);
            string target = Path.Combine(archiveDirectory, $"{fileName}.{next:D4}");

            if (File.Exists(_filePath))
                File.Move(_filePath, target, overwrite: true);

            _linesWritten = 0;
            _nextRollAttemptAt = 0;
        }
        catch (Exception ex)
        {
            _linesWritten = CountLines(_filePath, out _);
            _nextRollAttemptAt = _linesWritten + 1 + Math.Max(1, rotation.MaxLines / 20);
            ReportMaintenanceFailure("roll", ex, onWorker: true);
            return;
        }

        if (PruneArchives(onWorker: true))
            ReportMaintenanceRecovered(onWorker: true);
    }

    private void ReportMaintenanceFailure(string step, Exception error, bool onWorker)
    {
        if (_maintenanceFailures++ > 0) return;

        string fileName = Path.GetFileName(_filePath);
        OffWorkerReport.Run(onWorker, () => DeckleDiagnosticsSource.Log.RotationFailed(
            fileName, step, ExceptionTypeName.Of(error), error.Message));
    }

    private void ReportMaintenanceRecovered(bool onWorker)
    {
        int failures = _maintenanceFailures;
        if (failures == 0) return;
        _maintenanceFailures = 0;

        string fileName = Path.GetFileName(_filePath);
        OffWorkerReport.Run(onWorker, () => DeckleDiagnosticsSource.Log.RotationRecovered(fileName, failures));
    }


    private string ArchiveDirectory() =>
        Path.Combine(Path.GetDirectoryName(_filePath) ?? string.Empty, "archive");

    private bool PruneArchives(bool onWorker)
    {
        int? cap = _rotation?.MaxArchives;
        if (cap is null) return true;

        try
        {
            string archiveDirectory = ArchiveDirectory();
            if (!Directory.Exists(archiveDirectory)) return true;

            string fileName = Path.GetFileName(_filePath);
            List<(int Number, string Path)> generations =
                [.. EnumerateGenerations(archiveDirectory, fileName)];

            generations.Sort(static (a, b) => a.Number.CompareTo(b.Number));

            int excess = generations.Count - cap.Value;
            if (excess <= 0) return true;

            int pruned = 0;
            Exception? deleteError = null;
            for (int i = 0; i < excess; i++)
            {
                try
                {
                    File.Delete(generations[i].Path);
                    pruned++;
                }
                catch (Exception ex)
                {
                    deleteError = ex;
                    break;
                }
            }

            if (pruned > 0)
            {
                int kept = generations.Count - pruned;
                OffWorkerReport.Run(onWorker, () => DeckleDiagnosticsSource.Log.ArchivesPruned(pruned, fileName, kept));
            }

            if (deleteError is null) return true;
            ReportMaintenanceFailure("prune", deleteError, onWorker);
            return false;
        }
        catch (Exception ex)
        {
            ReportMaintenanceFailure("prune", ex, onWorker);
            return false;
        }
    }

    private static int NextGeneration(string archiveDirectory, string fileName)
    {
        int max = 0;
        foreach ((int number, _) in EnumerateGenerations(archiveDirectory, fileName))
        {
            if (number > max) max = number;
        }

        return max + 1;
    }

    private static IEnumerable<(int Number, string Path)> EnumerateGenerations(
        string archiveDirectory,
        string fileName)
    {
        string prefix = fileName + ".";
        foreach (string path in Directory.EnumerateFiles(archiveDirectory, prefix + "*"))
        {
            string suffix = System.IO.Path.GetFileName(path)[prefix.Length..];
            if (suffix.EndsWith(CompressedSuffix, StringComparison.Ordinal))
                suffix = suffix[..^CompressedSuffix.Length];
            if (int.TryParse(
                    suffix,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int generation))
            {
                yield return (generation, path);
            }
        }
    }

    private static long CountLines(string path, out Exception? error)
    {
        error = null;
        try
        {
            if (!File.Exists(path)) return 0;

            long count = 0;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buffer = new byte[64 * 1024];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (int i = 0; i < read; i++)
                    if (buffer[i] == (byte)'\n') count++;
            }
            return count;
        }
        catch (Exception ex)
        {
            error = ex;
            return 0;
        }
    }
}
