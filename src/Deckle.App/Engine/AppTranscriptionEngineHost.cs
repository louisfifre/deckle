using Deckle.Audio;
using Deckle.Diagnostics.Telemetry;
using Deckle.Llm.Rewrite;
using Deckle.Modules;
using Deckle.Transcription;

namespace Deckle.App;

internal sealed class AppTranscriptionEngineHost : ITranscriptionEngineHost
{
    public TranscriptionSettings Transcription => TranscriptionSettingsService.Instance.Current;
    public CaptureSettings       Audio         => CaptureSettingsService.Instance.Current;
    public TelemetrySettings     Telemetry     => TelemetrySettingsService.Instance.Current;

    public LlmSettings Llm => RewriteAvailability.Settings(
        ModulePresence.IsPresent(ModuleIds.Rewrite),
        () => LlmSettingsService.Instance.Current);

    public string ResolveModelsDirectory() => TranscriptionSettingsService.Instance.ResolveModelsDirectory();
}
