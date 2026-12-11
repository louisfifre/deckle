namespace Deckle.Transcription;

internal readonly record struct PipelineProduction(
    string RawText,
    ReadOnlyMemory<float> RawAudio,
    ReadOnlyMemory<float> BackendAudio,
    long TotalTranscribeMs,
    long InitMs,
    int NSegments,
    TranscriptionEngine.StreamingRewrite? StreamingRewrite = null);
