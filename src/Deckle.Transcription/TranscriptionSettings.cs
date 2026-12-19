using Deckle.Transcription;

namespace Deckle.Transcription;

public sealed class TranscriptionSettings
{
    public string ModelsDirectory { get; set; } = "";

    public EngineSettings          Engine          { get; set; } = new();
    public StreamingSettings       Streaming       { get; set; } = new();
    public LexiconSettings         Lexicon         { get; set; } = new();
}

public sealed class LexiconSettings
{
    public List<string> Terms { get; set; } = [];

    public Dictionary<string, List<string>> HeardForms { get; set; } = [];

    public bool BoostEnabled { get; set; } = true;
}

public enum PipelineStrategyKind { Monolithic, Streaming }

public sealed class StreamingSettings
{
    public PipelineStrategyKind Strategy   { get; set; } = PipelineStrategyKind.Streaming;
    public SegmenterSettings    Segmenter  { get; set; } = new();
    public SpeechTrimSettings   SpeechTrim { get; set; } = new();
}

public sealed class SpeechTrimSettings
{
    public float Threshold { get; set; } = 0.5f;

    public int MinSilenceDurationMs { get; set; } = 100;

    public int SpeechPadMs { get; set; } = 30;
}

public sealed class EngineSettings
{
    public const string DefaultParakeetFolderName = "parakeet-tdt-0.6b-v3-ultra";

    public string ParakeetModelDirectory { get; set; } = "";

    public ParakeetEncoderPrecision ParakeetEncoder { get; set; } = ParakeetEncoderPrecision.Fp32;

    public bool UseGpu { get; set; } = true;
}