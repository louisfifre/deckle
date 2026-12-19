using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Projects;

public sealed class ProjectReadings : IDisposable
{
    public const int MaxParallelReads = 3;

    private readonly IProjectReader _reader;
    private readonly SemaphoreSlim _slots = new(MaxParallelReads);
    private readonly Dictionary<string, ProjectReading> _readings = [];
    private readonly Dictionary<string, Task> _inFlight = [];
    private readonly object _gate = new();
    private readonly CancellationTokenSource _lifetime = new();

    public ProjectReadings(IProjectReader reader) => _reader = reader;

    public event Action<string>? ReadingChanged;

    public ProjectReading? Get(string projectId)
    {
        lock (_gate) return _readings.GetValueOrDefault(projectId);
    }

    public void Forget(string projectId)
    {
        lock (_gate) _readings.Remove(projectId);
    }

    public async Task RefreshAsync(IEnumerable<ProjectEntry> projects, CancellationToken cancellation)
    {
        var clock = Stopwatch.StartNew();
        List<Task> reads = [.. projects.Select(ReadOnceAsync)];
        if (reads.Count == 0) return;

        try
        {
            await Task.WhenAll(reads).WaitAsync(cancellation).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }
        DeckleProjectsSource.Log.ProjectsRead(reads.Count, clock.ElapsedMilliseconds);
    }

    public void Dispose() => _lifetime.Cancel();

    private Task ReadOnceAsync(ProjectEntry project)
    {
        lock (_gate)
        {
            if (_inFlight.TryGetValue(project.Id, out Task? running)) return running;
            Task task = Task.Run(() => ReadAsync(project, _lifetime.Token), CancellationToken.None);
            _inFlight[project.Id] = task;
            return task;
        }
    }

    private async Task ReadAsync(ProjectEntry project, CancellationToken cancellation)
    {
        try
        {
            await _slots.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                ProjectReading reading = await _reader.ReadAsync(project.Path, cancellation).ConfigureAwait(false);
                lock (_gate) _readings[project.Id] = reading;
            }
            finally
            {
                _slots.Release();
            }
            ReadingChanged?.Invoke(project.Id);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            DeckleProjectsSource.Log.ReadingFailed(ExceptionTypeName.Of(ex));
        }
        finally
        {
            lock (_gate) _inFlight.Remove(project.Id);
        }
    }
}
