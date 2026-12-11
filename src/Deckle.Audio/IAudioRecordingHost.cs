namespace Deckle.Audio;

public interface IAudioRecordingHost
{
    string AudioInputEndpointId { get; }

    int MaxRecordingDurationSeconds { get; }

    double VoiceLevelDbfs { get; }

    string RecordingPurpose => "dictation";

    bool RetainsAudio => true;

    bool ExclusiveMode => false;
}
