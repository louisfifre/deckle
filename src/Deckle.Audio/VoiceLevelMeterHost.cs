namespace Deckle.Audio;

internal sealed class VoiceLevelMeterHost(string endpointId, double voiceLevelDbfs) : IAudioRecordingHost
{
    public const string Purpose = "voice_meter";

    public string AudioInputEndpointId => endpointId;
    public int MaxRecordingDurationSeconds => 0;
    public double VoiceLevelDbfs => voiceLevelDbfs;
    public string RecordingPurpose => Purpose;
    public bool RetainsAudio => false;
}
