namespace Deckle.App;

internal sealed class TranscribeRewriteHistory
{
    private readonly Stack<string> _undo = new();
    private readonly Stack<string> _redo = new();

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public void Record(string before)
    {
        _undo.Push(before);
        _redo.Clear();
    }

    public void Withdraw()
    {
        if (_undo.Count > 0) _undo.Pop();
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }

    public string? Undo(string current)
    {
        if (_undo.Count == 0) return null;
        _redo.Push(current);
        return _undo.Pop();
    }

    public string? Redo(string current)
    {
        if (_redo.Count == 0) return null;
        _undo.Push(current);
        return _redo.Pop();
    }
}
