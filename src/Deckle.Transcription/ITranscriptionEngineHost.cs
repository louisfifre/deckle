using Deckle.Audio;
using Deckle.Diagnostics.Telemetry;
using Deckle.Llm.Rewrite;

namespace Deckle.Transcription;

public interface ITranscriptionEngineHost
{
    TranscriptionSettings Transcription { get; }
    CaptureSettings       Audio         { get; }
    TelemetrySettings     Telemetry     { get; }
    LlmSettings           Llm           { get; }

    string ResolveModelsDirectory();
}
