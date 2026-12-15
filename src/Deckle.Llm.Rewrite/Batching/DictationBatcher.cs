using System.Text;

namespace Deckle.Llm.Rewrite;

// Cuts a running dictation into batches that can be rewritten while the
// speaker keeps talking. Pure: no threads, no I/O, one caller at a time
// (DictationBatchRewriter owns the locking).
//
// Utterances join the way the take assembles them in TranscriptionEngine: a
// space, or a paragraph break before an utterance that starts a paragraph.
//
// When a batch closes: at the first utterance that brings the accumulated
// text to the threshold. Every utterance ends on a silence the speaker made,
// so the seam falls where the speaker breathed. Below the threshold a batch
// never closes, because a short batch gives the profile too little context to
// condense a repeated idea.
//
// The carry: a close keeps the unfinished sentence at the end of the text out
// of the batch and starts the next batch with it (SentenceBoundary explains
// why). The seam before the carried fragment is a paragraph break when one
// sat there in the text. Flush at Stop has no next batch to carry into, so
// everything goes.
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

    // The size a batch closes at. It may change while a batch is open, when a
    // step with blocks of another size takes over: the open batch then closes
    // at the new size.
    public int ThresholdChars
    {
        get => _threshold;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            _threshold = value;
        }
    }

    // The text of the open batch, carry included: what a reader of the take
    // sees after the closed batches, before the model has touched it.
    public string OpenText => _open.ToString().Trim();

    // Whether a paragraph break sits between the last closed batch and the
    // open text.
    public bool OpenStartsParagraph => _openStartsParagraph;

    // Appends one utterance and returns the batch it closed, or null while the
    // batch stays open. Blank utterances are ignored.
    public DictationBatch? Push(string text, bool startsParagraph)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        if (_open.Length > 0) _open.Append(startsParagraph ? "\n\n" : " ");
        else _openStartsParagraph = startsParagraph;
        _open.Append(text.Trim());

        return _open.Length < _threshold ? null : Close();
    }

    // Closes whatever remains, carry included, or returns null when nothing
    // but whitespace is left.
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
