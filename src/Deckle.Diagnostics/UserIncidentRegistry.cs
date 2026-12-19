namespace Deckle.Diagnostics;

public sealed record UserIncident(string Id, string Reason, string? Module, string? PageTag);

public sealed class UserIncidentRegistry
{
    public static UserIncidentRegistry Instance { get; } = new();

    private readonly object _gate = new();

    private readonly List<Declaration> _declarations = [];
    private readonly Dictionary<string, OpenEntry> _open = new(StringComparer.Ordinal);
    private long _openSequence;

    private readonly object _faultGate = new();
    private bool _listenerFaulted;
    private int _listenerFailures;
    private int _failuresInFault;

    internal UserIncidentRegistry() { }

    public event Action? Changed;

    public int ListenerFailures
    {
        get { lock (_faultGate) return _listenerFailures; }
    }

    public void Declare(string id, string module, string pageTag)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentException.ThrowIfNullOrEmpty(module);
        ArgumentException.ThrowIfNullOrEmpty(pageTag);

        bool affectsOpen;
        lock (_gate)
        {
            int index = _declarations.FindIndex(d => d.Id == id);
            var declaration = new Declaration(id, module, pageTag);
            if (index < 0) _declarations.Add(declaration);
            else _declarations[index] = declaration;
            affectsOpen = _open.ContainsKey(id);
        }
        if (affectsOpen) RaiseChanged();
    }

    public void Open(string id, string reason)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);

        bool added;
        lock (_gate)
            added = _open.TryAdd(id, new OpenEntry(reason ?? "", ++_openSequence));
        if (added) RaiseChanged();
    }

    public void Close(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);

        bool removed;
        lock (_gate)
            removed = _open.Remove(id);
        if (removed) RaiseChanged();
    }

    public bool IsOpen(string id)
    {
        lock (_gate) return _open.ContainsKey(id);
    }

    public IReadOnlyList<UserIncident> Snapshot()
    {
        lock (_gate)
        {
            var result = new List<UserIncident>(_open.Count);
            foreach (Declaration declaration in _declarations)
            {
                if (_open.TryGetValue(declaration.Id, out OpenEntry entry))
                    result.Add(new UserIncident(declaration.Id, entry.Reason, declaration.Module, declaration.PageTag));
            }
            foreach (var (id, entry) in _open.OrderBy(pair => pair.Value.Sequence))
            {
                if (_declarations.Exists(d => d.Id == id)) continue;
                result.Add(new UserIncident(id, entry.Reason, Module: null, PageTag: null));
            }
            return result;
        }
    }

    private void RaiseChanged()
    {
        Action? changed = Changed;
        if (changed is null) return;

        Exception? firstError = null;
        string? firstListener = null;
        int failures = 0;
        foreach (Action listener in changed.GetInvocationList().Cast<Action>())
        {
            try
            {
                listener();
            }
            catch (Exception ex)
            {
                failures++;
                if (firstError is null)
                {
                    firstError = ex;
                    firstListener = NameOf(listener);
                }
            }
        }

        ReportListenerHealth(failures, firstListener, firstError);
    }

    private void ReportListenerHealth(int failures, string? listener, Exception? error)
    {
        bool opened = false;
        int recoveredAfter = -1;
        lock (_faultGate)
        {
            if (failures > 0)
            {
                _listenerFailures += failures;
                _failuresInFault += failures;
                if (!_listenerFaulted)
                {
                    _listenerFaulted = true;
                    opened = true;
                }
            }
            else if (_listenerFaulted)
            {
                _listenerFaulted = false;
                recoveredAfter = _failuresInFault;
                _failuresInFault = 0;
            }
        }

        if (opened)
        {
            DeckleDiagnosticsSource.Log.IncidentListenerFaulted(
                listener ?? "(unknown)", ExceptionTypeName.Of(error, "(unknown)"), error?.Message ?? "");
        }
        if (recoveredAfter >= 0)
            DeckleDiagnosticsSource.Log.IncidentListenerRecovered(recoveredAfter);
    }

    private static string NameOf(Action listener)
    {
        var method = listener.Method;
        string type = method.DeclaringType?.Name ?? "(unknown)";
        return type + "." + method.Name;
    }

    private sealed record Declaration(string Id, string Module, string PageTag);

    private readonly record struct OpenEntry(string Reason, long Sequence);
}
