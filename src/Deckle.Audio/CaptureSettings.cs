using Deckle.Audio;

namespace Deckle.Audio;

public sealed class CaptureSettings
{
    public string AudioInputEndpointId { get; set; } = "";

    // WASAPI exclusive mode keeps every other application off the microphone, hence off by default; a refusing device falls back to shared.
    public bool ExclusiveMode { get; set; } = false;

    public int MaxRecordingDurationSeconds { get; set; } = 0;

    public double VoiceLevelDbfs { get; set; } = -45.0;

    public PreprocessingSettings Preprocessing { get; set; } = new();
}
