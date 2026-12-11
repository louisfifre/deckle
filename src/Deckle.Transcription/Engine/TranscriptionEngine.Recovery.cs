using System.Text;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private IDisposable? FeedRecovery()
    {
        DictationRecoveryStore? store = _recovery;
        if (store is null) return null;

        var buffer = new StringBuilder();
        bool pendingParagraphBreak = false;
        Action<TranscribedUtterance> handler = u =>
        {
            if (buffer.Length > 0) buffer.Append(pendingParagraphBreak ? "\n\n" : " ");
            buffer.Append(u.Text);
            pendingParagraphBreak = u.EndedOnSilence;
            string text = buffer.ToString();
            if (!string.IsNullOrWhiteSpace(text)) store.TryWrite(text);
        };
        UtteranceTranscribed += handler;
        return new UtteranceSubscription(this, handler);
    }

    private void ClearRecovery() => _recovery?.Delete();
}
