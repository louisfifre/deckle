namespace Deckle.Audio.Internal;

internal sealed class LowAudioTracker(double voiceLevelDbfs)
{
    public const int NormalVoiceSustainedMs = 200;
    public const int WarnAfterSilenceMs = 5000;

    private readonly VoiceDetector _voice = new(voiceLevelDbfs);
    private int _healthyVoiceConsecutiveMs;
    private bool _userVoiceConfirmed;
    private bool _warned;

    public int RecordingMs { get; private set; }

    public double VoiceLevelDbfs => _voice.ExitDbfs;

    public bool Observe(float rms, int windowMs)
    {
        RecordingMs += windowMs;

        if (!_userVoiceConfirmed)
        {
            if (_voice.Push(rms))
            {
                _healthyVoiceConsecutiveMs += windowMs;
                if (_healthyVoiceConsecutiveMs >= NormalVoiceSustainedMs)
                    _userVoiceConfirmed = true;
            }
            else
            {
                _healthyVoiceConsecutiveMs = 0;
            }
        }

        if (_warned || _userVoiceConfirmed || RecordingMs < WarnAfterSilenceMs)
            return false;

        _warned = true;
        return true;
    }
}
