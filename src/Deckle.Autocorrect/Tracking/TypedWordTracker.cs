using System.Text;

namespace Deckle.Autocorrect;

public sealed class TypedWordTracker
{
    internal const int BufferCap = 64;

    private readonly StringBuilder _buffer = new();

    private string? _previousWord;
    private string? _previousPreviousWord;

    private bool _editWindowOpen;
    private bool _reopened;
    private string? _lastCommittedWord;
    private bool _lastBoundaryAttached;
    private string? _wordBeforeLast;
    private string? _word2BeforeLast;
    private string? _originalForEdit;

    private const int SeparatorRunCap = 8;
    private readonly StringBuilder _separators = new();
    private bool _separatorsValid;
    private bool _reconcilingExternalMutation;

    public Action<WordCommit>? WordCommitted;
    public Action<WordEdit>? WordEdited;

    public Action<ResetReason, bool>? TrackerReset;

    public string CurrentWord => _buffer.ToString();

    public void OnKeystroke(Keystroke k)
    {
        switch (k.Kind)
        {
            case KeystrokeKind.Text:
                foreach (char c in k.Text)
                    ProcessChar(c, k.TimestampMs);
                break;

            case KeystrokeKind.Backspace:
                ProcessBackspace();
                break;

            case KeystrokeKind.Enter:
                Reset(ResetReason.Enter);
                break;

            case KeystrokeKind.Tab:
            case KeystrokeKind.Navigation:
                Reset(ResetReason.Navigation);
                break;

            case KeystrokeKind.Escape:
                Reset(ResetReason.Escape);
                break;

            case KeystrokeKind.Shortcut:
                Reset(ResetReason.Shortcut);
                break;

            case KeystrokeKind.Delete:
                Reset(ResetReason.Delete);
                break;

            case KeystrokeKind.DeadKey:
                Reset(ResetReason.DeadKey);
                break;

            case KeystrokeKind.Other:
                break;
        }
    }

    public void NotifyPointerInteraction() => Reset(ResetReason.PointerInteraction);

    public void NotifyFocusChanged() => Reset(ResetReason.FocusChanged);

    public void NotifyExternalMutation() => Reset(ResetReason.ExternalMutation);

    internal bool TryReconcileExternalMutation(int backspaces, string replacement)
    {
        if (backspaces <= 0 || replacement.Length == 0)
            return false;

        int knownSuffix = _buffer.Length;
        if (knownSuffix == 0 && _editWindowOpen && !_reopened && _lastCommittedWord is not null)
            knownSuffix = _lastCommittedWord.Length + (_lastBoundaryAttached ? 0 : 1);
        if (backspaces > knownSuffix || replacement.Length > BufferCap + 1)
            return false;

        bool boundarySeen = false;
        for (int i = 0; i < replacement.Length; i++)
        {
            char c = replacement[i];
            if (WordBoundaries.IsWordChar(c) || WordBoundaries.IsApostrophe(c))
            {
                if (boundarySeen) return false;
                continue;
            }

            if (i != replacement.Length - 1)
                return false;
            boundarySeen = true;
        }

        _reconcilingExternalMutation = true;
        try
        {
            for (int i = 0; i < backspaces; i++)
                ProcessBackspace();
            foreach (char c in replacement)
                ProcessChar(c, timestampMs: 0);
            return true;
        }
        finally
        {
            _reconcilingExternalMutation = false;
        }
    }

    public void ReplaceLastCommitted(string replacement)
    {
        if (!_editWindowOpen || _reopened || _lastCommittedWord is null) return;
        _lastCommittedWord = replacement;
        _previousWord = replacement;
    }

    private void ProcessChar(char c, double timestampMs)
    {
        if (WordBoundaries.IsApostrophe(c))
        {
            ProcessApostrophe(timestampMs);
            return;
        }

        if (WordBoundaries.IsWordChar(c))
        {
            if (_editWindowOpen && !_reopened)
                CloseEditWindow();

            _buffer.Append(c);
            if (_buffer.Length > BufferCap)
            {
                Reset(ResetReason.BufferLimit);
            }
            return;
        }

        ProcessBoundary(c, timestampMs);
    }

    private void ProcessApostrophe(double timestampMs)
    {
        if (_buffer.Length > 0 && WordBoundaries.IsElisionPrefix(_buffer.ToString()))
        {
            _buffer.Append('\'');
            Commit('\'', timestampMs);
            return;
        }

        if (_buffer.Length > 0)
        {
            _buffer.Append('\'');
            return;
        }

        AppendSeparator('\'');
        if (_editWindowOpen)
            CloseEditWindow();
    }

    private void ProcessBoundary(char boundary, double timestampMs)
    {
        if (_buffer.Length == 0)
        {
            AppendSeparator(boundary);
            if (_editWindowOpen)
                CloseEditWindow();
            return;
        }

        Commit(boundary, timestampMs);
    }

    private void ProcessBackspace()
    {
        if (_buffer.Length > 0)
        {
            _buffer.Length--;
            return;
        }

        InvalidateSeparators();
        if (_editWindowOpen && !_reopened && _lastCommittedWord is not null)
        {
            _buffer.Append(_lastBoundaryAttached ? _lastCommittedWord[..^1] : _lastCommittedWord);
            _previousWord = _wordBeforeLast;
            _previousPreviousWord = _word2BeforeLast;
            _originalForEdit = _lastCommittedWord;
            _reopened = true;
            return;
        }

        if (_reopened)
        {
            Reset(ResetReason.Navigation);
            return;
        }
    }

    private void Commit(char boundary, double timestampMs)
    {
        string word = _buffer.ToString();
        string? wordBeforeThis = _previousWord;
        string? word2BeforeThis = _previousPreviousWord;
        bool wasReopened = _reopened;
        string? original = _originalForEdit;

        string precedingSeparators = _separatorsValid && !wasReopened ? _separators.ToString() : string.Empty;
        _separators.Clear();
        _separators.Append(WordBoundaries.DisplaySeparator(boundary));
        _separatorsValid = true;

        _previousPreviousWord = _previousWord;
        _previousWord = word;
        _buffer.Clear();

        _lastCommittedWord = word;
        _lastBoundaryAttached = WordBoundaries.DisplaySeparator(boundary).Length == 0;
        _wordBeforeLast = wordBeforeThis;
        _word2BeforeLast = word2BeforeThis;
        _originalForEdit = null;
        _editWindowOpen = true;
        _reopened = false;

        if (!_reconcilingExternalMutation)
        {
            WordCommitted?.Invoke(
                new WordCommit(word, boundary, wordBeforeThis, word2BeforeThis, timestampMs, wasReopened,
                    precedingSeparators));

            if (wasReopened && original is not null && !string.Equals(original, word, StringComparison.Ordinal))
                WordEdited?.Invoke(new WordEdit(original, word, timestampMs));
        }
    }

    private void CloseEditWindow()
    {
        _editWindowOpen = false;
        _reopened = false;
        _lastCommittedWord = null;
        _wordBeforeLast = null;
        _word2BeforeLast = null;
        _originalForEdit = null;
    }

    private void Reset(ResetReason reason)
    {
        bool droppedPartialWord = _buffer.Length > 0;
        _buffer.Clear();
        _previousWord = null;
        _previousPreviousWord = null;
        InvalidateSeparators();
        CloseEditWindow();
        TrackerReset?.Invoke(reason, droppedPartialWord);
    }

    private void AppendSeparator(char c)
    {
        if (!_separatorsValid) return;
        if (_separators.Length >= SeparatorRunCap)
        {
            InvalidateSeparators();
            return;
        }
        _separators.Append(c);
    }

    private void InvalidateSeparators()
    {
        _separators.Clear();
        _separatorsValid = false;
    }
}
