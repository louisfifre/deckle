using System.Text;

namespace Deckle.Autocorrect.Tests;

internal sealed class SimulatedTextSurface
{
    private readonly object _lock = new();
    private readonly StringBuilder _text = new();

    public string Text
    {
        get { lock (_lock) return _text.ToString(); }
    }

    public void Type(char value)
    {
        lock (_lock) _text.Append(value);
    }

    public void Backspace()
    {
        lock (_lock)
            if (_text.Length > 0)
                _text.Length--;
    }

    public bool ReplaceSuffix(string current, string target)
    {
        lock (_lock)
        {
            if (_text.Length < current.Length)
                return false;

            int start = _text.Length - current.Length;
            for (int i = 0; i < current.Length; i++)
                if (_text[start + i] != current[i])
                    return false;

            _text.Length = start;
            _text.Append(target);
            return true;
        }
    }

    public void ApplyBlindReplacement(string current, string target)
    {
        InjectionPlan plan = InjectionPlan.Compute(current, target);
        lock (_lock)
        {
            _text.Length = Math.Max(0, _text.Length - plan.Backspaces);
            _text.Append(plan.Text);
        }
    }
}
