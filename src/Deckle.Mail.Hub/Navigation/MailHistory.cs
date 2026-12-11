namespace Deckle.Mail.Hub;

public sealed class MailHistory
{
    private readonly List<MailDestination> _stack = [];

    public MailDestination? Current => _stack.Count == 0 ? null : _stack[^1];

    public bool CanGoBack => _stack.Count > 1;

    public int Depth => _stack.Count;

    public void Go(MailDestination destination)
    {
        if (Current == destination) return;
        _stack.Add(destination);
    }

    public MailDestination? Back(Func<MailDestination, bool>? stillExists = null)
    {
        while (_stack.Count > 1)
        {
            _stack.RemoveAt(_stack.Count - 1);
            if (stillExists is null || stillExists(_stack[^1])) return _stack[^1];
        }
        return null;
    }

    public void Reset(MailDestination destination)
    {
        _stack.Clear();
        _stack.Add(destination);
    }
}
