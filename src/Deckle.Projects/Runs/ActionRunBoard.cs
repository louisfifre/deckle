namespace Deckle.Projects;

public sealed class ActionRunBoard
{
    private readonly object _gate = new();
    private readonly Dictionary<string, ActionRun> _active = [];
    private readonly Dictionary<string, Dictionary<ActionRef, ActionResult>> _results = [];

    public event Action<string>? Changed;

    public ActionRun? ActiveRun(string projectId)
    {
        lock (_gate) return _active.GetValueOrDefault(projectId);
    }

    public ActionResult? LastResult(string projectId, ActionRef action)
    {
        lock (_gate) return _results.TryGetValue(projectId, out var byAction) ? byAction.GetValueOrDefault(action) : null;
    }

    public ActionRun? Begin(string projectId, ActionRun run)
    {
        lock (_gate)
        {
            if (_active.ContainsKey(projectId)) return null;
            _active[projectId] = run;
            if (_results.TryGetValue(projectId, out var byAction)) byAction.Remove(run.Action);
        }
        Changed?.Invoke(projectId);
        return run;
    }

    public void NoteFallback(string projectId)
    {
        lock (_gate)
        {
            if (!_active.TryGetValue(projectId, out ActionRun? run) || run.UsedFallback) return;
            _active[projectId] = run with { UsedFallback = true };
        }
        Changed?.Invoke(projectId);
    }

    public void End(string projectId, RunOutcome outcome, int? exitCode, DateTimeOffset endedAt)
    {
        lock (_gate)
        {
            if (!_active.Remove(projectId, out ActionRun? run)) return;
            if (!_results.TryGetValue(projectId, out var byAction)) _results[projectId] = byAction = [];
            byAction[run.Action] = new ActionResult(outcome, exitCode, endedAt, run.UsedFallback, run.Title);
        }
        Changed?.Invoke(projectId);
    }

    public void Abort(string projectId)
    {
        lock (_gate)
        {
            if (!_active.Remove(projectId)) return;
        }
        Changed?.Invoke(projectId);
    }

    public void Forget(string projectId)
    {
        lock (_gate)
        {
            _active.Remove(projectId);
            _results.Remove(projectId);
        }
    }
}
