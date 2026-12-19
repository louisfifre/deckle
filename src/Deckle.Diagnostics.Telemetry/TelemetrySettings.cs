namespace Deckle.Diagnostics.Telemetry;

public sealed class TelemetrySettings
{
    public bool CorpusEnabled        { get; set; } = false;
    public bool RecordAudioCorpus    { get; set; } = false;

    public AudioCorpusContent AudioCorpusContent { get; set; } = AudioCorpusContent.MatchTranscription;

    public string StorageDirectory { get; set; } = "";
}

public enum AudioCorpusContent
{
    MatchTranscription,
    AlwaysRaw,
}
