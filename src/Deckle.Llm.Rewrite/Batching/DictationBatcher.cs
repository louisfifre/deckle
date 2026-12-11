using System.Text;

namespace Deckle.Llm.Rewrite;

public sealed class DictationBatcher
{
    int _threshold;
    readonly StringBuilder _open = new();
    bool _pendingParagraphBreak;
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

    public DictationBatch? Push(string text, bool endedOnSilence)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        if (_open.Length > 0) _open.Append(_pendingParagraphBreak ? "\n\n" : " ");
        _open.Append(text.Trim());
        _pendingParagraphBreak = endedOnSilence;

        int length = _open.Length;
        if (length < _threshold) return null;
        if (!endedOnSilence && length < 2 * _threshold) return null;

        return Close(endedOnSilence);
    }

    public DictationBatch? Flush()
    {
        string text = _open.ToString().Trim();
        bool endsOnPause = _pendingParagraphBreak;
        _open.Clear();
        _pendingParagraphBreak = false;

        if (text.Length == 0) return null;
        return new DictationBatch(_nextIndex++, text, endsOnPause);
    }

    DictationBatch Close(bool endedOnSilence)
    {
        string full = _open.ToString();
        var (complete, carry) = SentenceBoundary.SplitUnfinishedTail(full);
        _open.Clear();

        if (carry.Length == 0)
        {
            _pendingParagraphBreak = false;
            return new DictationBatch(_nextIndex++, complete, endedOnSilence);
        }

        bool breakBeforeCarry = GapContainsParagraphBreak(full, complete.Length);
        _open.Append(carry);
        _pendingParagraphBreak = endedOnSilence;
        return new DictationBatch(_nextIndex++, complete, breakBeforeCarry);
    }

    static bool GapContainsParagraphBreak(string full, int from)
    {
        for (int i = from; i < full.Length && char.IsWhiteSpace(full[i]); i++)
            if (full[i] == '\n') return true;
        return false;
    }
}
