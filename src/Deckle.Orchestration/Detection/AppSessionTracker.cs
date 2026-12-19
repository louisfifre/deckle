using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public sealed record ActiveSession(AppEntry Entry, IReadOnlyList<int> ProcessIds);

public enum SessionEndReason
{
    Exited,
    EntryRemoved,
    EntryDisabled,
    Shutdown,
}

public sealed class AppSessionTracker
{
    private readonly Func<IReadOnlyList<AppEntry>> _entriesSnapshot;
    private readonly object _lock = new();
    private readonly Dictionary<string, SessionState> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<int, string> _entryIdByPid = new();
    private readonly Queue<Pending> _outbox = new();
    private bool _delivering;

    public AppSessionTracker(Func<IReadOnlyList<AppEntry>> entriesSnapshot)
    {
        ArgumentNullException.ThrowIfNull(entriesSnapshot);
        _entriesSnapshot = entriesSnapshot;
    }

    public event Action<AppEntry, int>? ProcessTracked;

    public event Action<AppEntry, int>? SessionStarted;

    public event Action<AppEntry, SessionEndReason>? SessionEnded;

    public IReadOnlyList<ActiveSession> Sessions
    {
        get
        {
            lock (_lock)
            {
                return _sessions.Values
                    .Select(s => new ActiveSession(s.Entry, [.. s.ProcessIds]))
                    .ToList();
            }
        }
    }

    public void OnProcessSeen(int pid, string? processName, string? executablePath)
    {
        AppEntry? entry = AppMatcher.Match(_entriesSnapshot(), processName, executablePath);
        if (entry is null) return;

        lock (_lock)
        {
            if (_entryIdByPid.ContainsKey(pid)) return;
            _entryIdByPid[pid] = entry.Id;

            if (_sessions.TryGetValue(entry.Id, out SessionState? session))
            {
                session.ProcessIds.Add(pid);
                AppEntry joined = session.Entry;
                _outbox.Enqueue(new Pending("process_tracked", joined.Id, () => ProcessTracked?.Invoke(joined, pid)));
            }
            else
            {
                _sessions[entry.Id] = new SessionState(entry, pid);
                _outbox.Enqueue(new Pending("process_tracked", entry.Id, () => ProcessTracked?.Invoke(entry, pid)));
                _outbox.Enqueue(new Pending("session_started", entry.Id, () => SessionStarted?.Invoke(entry, pid)));
            }
        }
        Deliver();
    }

    public void OnProcessExited(int pid)
    {
        lock (_lock)
        {
            if (!_entryIdByPid.Remove(pid, out string? entryId)) return;
            if (!_sessions.TryGetValue(entryId, out SessionState? session)) return;

            session.ProcessIds.Remove(pid);
            if (session.ProcessIds.Count == 0)
            {
                _sessions.Remove(entryId);
                EnqueueEnded(session.Entry, SessionEndReason.Exited);
            }
        }
        Deliver();
    }

    public void DropSessionsNotIn(IReadOnlyList<AppEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var listed = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (AppEntry e in entries)
        {
            listed[e.Id] = listed.GetValueOrDefault(e.Id) || e.Enabled;
        }

        lock (_lock)
        {
            foreach (SessionState session in _sessions.Values.ToList())
            {
                bool present = listed.TryGetValue(session.Entry.Id, out bool enabled);
                if (present && enabled) continue;
                EndLocked(session, present ? SessionEndReason.EntryDisabled : SessionEndReason.EntryRemoved);
            }
        }
        Deliver();
    }

    public void EndAll()
    {
        lock (_lock)
        {
            foreach (SessionState session in _sessions.Values.ToList())
            {
                EndLocked(session, SessionEndReason.Shutdown);
            }
        }
        Deliver();
    }

    private void EndLocked(SessionState session, SessionEndReason reason)
    {
        _sessions.Remove(session.Entry.Id);
        foreach (int pid in session.ProcessIds) _entryIdByPid.Remove(pid);
        EnqueueEnded(session.Entry, reason);
    }

    private void EnqueueEnded(AppEntry ended, SessionEndReason reason) =>
        _outbox.Enqueue(new Pending("session_ended", ended.Id, () => SessionEnded?.Invoke(ended, reason)));

    private void Deliver()
    {
        lock (_lock)
        {
            if (_delivering) return;
            _delivering = true;
        }

        while (true)
        {
            Pending next;
            lock (_lock)
            {
                if (_outbox.Count == 0)
                {
                    _delivering = false;
                    return;
                }
                next = _outbox.Dequeue();
            }

            try
            {
                next.Invoke();
            }
            catch (Exception ex)
            {
                DeckleOrchestrationSource.Log.SessionHandlerFailed(
                    next.Kind, next.EntryId, ExceptionTypeName.Of(ex), ex.Message);
            }
        }
    }

    private readonly record struct Pending(string Kind, string EntryId, Action Invoke);

    private sealed class SessionState(AppEntry entry, int firstPid)
    {
        public AppEntry Entry { get; } = entry;

        public List<int> ProcessIds { get; } = [firstPid];
    }
}
