using Deckle.Diagnostics;

namespace Deckle.Diagnostics.Logging;

public sealed class LoggingSettings
{
    public bool ApplicationLogToDisk { get; set; } = false;

    public bool DetailedLogs { get; set; } = false;

    public bool AmbientDetails       { get; set; } = true;
    public bool TranscriptionDetails { get; set; } = true;
    public bool AutocorrectDetails   { get; set; } = true;
    public bool InputDetails         { get; set; } = true;
    public bool WindowingDetails     { get; set; } = true;
    public bool LlmDetails           { get; set; } = true;

    public bool Details(OperationalLogActivity activity) => activity switch
    {
        OperationalLogActivity.Ambient       => AmbientDetails,
        OperationalLogActivity.Transcription => TranscriptionDetails,
        OperationalLogActivity.Autocorrect   => AutocorrectDetails,
        OperationalLogActivity.Input         => InputDetails,
        OperationalLogActivity.Windowing     => WindowingDetails,
        OperationalLogActivity.Llm           => LlmDetails,
        _                                    => false,
    };

    public OperationalLogVerbosity Verbosity(OperationalLogActivity activity)
        => DetailedLogs && Details(activity)
            ? OperationalLogVerbosity.Details
            : OperationalLogVerbosity.Summary;
}

public static class TraceRetentionPolicy
{
    public const int LinesPerFile = 8000;

    public const int NormalArchives = 10;
    public const int DeveloperArchives = 170;

    public static int MaxArchives(bool developerMode)
        => developerMode ? DeveloperArchives : NormalArchives;
}
