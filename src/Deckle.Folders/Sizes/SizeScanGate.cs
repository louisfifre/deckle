namespace Deckle.Folders;

public sealed class SizeScanGate(Func<string, bool> holds)
{
    private readonly Lock _lock = new();
    private List<Action> _held = [];
    private bool _open;

    public int Held
    {
        get { lock (_lock) return _held.Count; }
    }

    public void Open()
    {
        List<Action> resume;
        lock (_lock)
        {
            _open = true;
            resume = _held;
            _held = [];
        }
        foreach (Action action in resume) action();
    }

    internal bool Defer(string folder, Action resume)
    {
        lock (_lock)
        {
            if (_open || !holds(folder)) return false;
            _held.Add(resume);
            return true;
        }
    }
}
