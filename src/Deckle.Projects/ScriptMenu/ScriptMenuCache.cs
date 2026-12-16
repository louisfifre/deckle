namespace Deckle.Projects;

public sealed class ScriptMenuCache(IScriptMenuReader reader, ProjectStore store) : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly object _gate = new();
    private readonly Dictionary<string, IReadOnlyList<ScriptMenuEntry>> _listed = [];
    private readonly Dictionary<string, Task<ScriptMenuListing>> _inFlight = [];

    public IReadOnlyList<ScriptMenuEntry>? Cached(string projectId)
    {
        lock (_gate) return _listed.GetValueOrDefault(projectId);
    }

    public Task<ScriptMenuListing> GetAsync(ProjectEntry project, CancellationToken cancellation)
    {
        IReadOnlyList<ScriptMenuEntry>? cached = Cached(project.Id);
        return cached is not null
            ? Task.FromResult<ScriptMenuListing>(new ScriptMenuListing.Listed(cached))
            : RefreshAsync(project, cancellation);
    }

    public Task<ScriptMenuListing> RefreshAsync(ProjectEntry project, CancellationToken cancellation)
    {
        Task<ScriptMenuListing> shared;
        lock (_gate)
        {
            if (!_inFlight.TryGetValue(project.Id, out Task<ScriptMenuListing>? running))
            {
                running = Task.Run(() => ReadAsync(project, _lifetime.Token), CancellationToken.None);
                _inFlight[project.Id] = running;
            }
            shared = running;
        }
        return shared.WaitAsync(cancellation);
    }

    public void Dispose() => _lifetime.Cancel();

    public void Forget(string projectId)
    {
        lock (_gate) _listed.Remove(projectId);
    }

    private async Task<ScriptMenuListing> ReadAsync(ProjectEntry project, CancellationToken cancellation)
    {
        try
        {
            ScriptMenuListing listing = await reader.ListAsync(project.Path, cancellation).ConfigureAwait(false);
            if (listing is ScriptMenuListing.Listed listed)
            {
                lock (_gate) _listed[project.Id] = listed.Entries;
                store.RefreshPinned(project.Id, listed.Entries);
            }
            else
            {
                lock (_gate) _listed.Remove(project.Id);
            }
            return listing;
        }
        finally
        {
            lock (_gate) _inFlight.Remove(project.Id);
        }
    }
}
