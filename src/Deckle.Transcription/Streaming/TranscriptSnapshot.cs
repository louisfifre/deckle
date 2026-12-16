namespace Deckle.Transcription;

public enum TranscriptChangeKind
{
    Appended,
    Revised,
}

public sealed record TranscriptSnapshot(string Text, TranscriptChangeKind Kind);
