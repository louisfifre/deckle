using System.Text;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private IDisposable? FeedRecovery()
    {
        DictationRecoveryStore? store = _recovery;
        if (store is null) return null;

        var buffer = new StringBuilder();
        Action<TranscribedUtterance> handler = u =>
        {
            if (buffer.Length > 0) buffer.Append(u.StartsParagraph ? "\n\n" : " ");
            buffer.Append(u.Text);
            string text = buffer.ToString();
            if (!string.IsNullOrWhiteSpace(text)) store.TryWrite(text);
        };
        UtteranceTranscribed += handler;
        return new UtteranceSubscription(this, handler);
    }

    private void ClearRecovery() => _recovery?.Delete();
}
