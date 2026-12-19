using System.Text;

namespace Deckle.Llm.Rewrite;

public sealed class DictationBatcher
{
    int _threshold;
    readonly StringBuilder _open = new();
    bool _openStartsParagraph;
    int _nextIndex;

    public DictationBatcher(int thresholdChars)
    {
        ThresholdChars = thresholdChars;
    }

    public int ThresholdChars
    {
        get => _threshold;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _threshold = value;
        }
    }

    public string OpenText => _open.ToString().Trim();

    public bool OpenStartsParagraph => _openStartsParagraph;

    public DictationBatch? Push(string text, bool startsParagraph)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        if (_open.Length > 0) _open.Append(startsParagraph ? "\n\n" : " ");
        else _openStartsParagraph = startsParagraph;
        _open.Append(text.Trim());

        return _open.Length < _threshold ? null : Close();
    }

    public DictationBatch? Flush()
    {
        string text = _open.ToString().Trim();
        bool startsParagraph = _openStartsParagraph;
        _open.Clear();
        _openStartsParagraph = false;

        if (text.Length == 0) return null;
        return new DictationBatch(_nextIndex++, text, startsParagraph);
    }

    DictationBatch Close()
    {
        string full = _open.ToString();
        var (complete, carry) = SentenceBoundary.SplitUnfinishedTail(full);
        var batch = new DictationBatch(_nextIndex++, complete, _openStartsParagraph);
        _open.Clear();
        _open.Append(carry);
        _openStartsParagraph = carry.Length > 0 && GapContainsParagraphBreak(full, complete.Length);
        return batch;
    }

    static bool GapContainsParagraphBreak(string full, int from)
    {
        for (int i = from; i < full.Length && char.IsWhiteSpace(full[i]); i++)
            if (full[i] == '\n') return true;
        return false;
    }
}
