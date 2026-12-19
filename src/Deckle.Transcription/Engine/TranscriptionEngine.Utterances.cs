namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    public event Action<TranscribedUtterance>? UtteranceTranscribed;

    public event Action<TranscriptSnapshot>? TranscriptChanged;

    private void RaiseTranscriptChanged(string text, TranscriptChangeKind kind) =>
        TranscriptChanged?.Invoke(new TranscriptSnapshot(text, kind));
}
