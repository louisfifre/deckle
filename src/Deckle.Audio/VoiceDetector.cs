namespace Deckle.Audio;

public sealed class VoiceDetector
{
    public const double DefaultEntryMarginDb = 0.0;

    private readonly float _exitRms;
    private readonly float _entryRms;

    public VoiceDetector(double voiceLevelDbfs, double entryMarginDb = DefaultEntryMarginDb)
    {
        ExitDbfs  = voiceLevelDbfs;
        EntryDbfs = voiceLevelDbfs + entryMarginDb;

        _exitRms  = (float)Math.Pow(10.0, ExitDbfs / 20.0);
        _entryRms = (float)Math.Pow(10.0, EntryDbfs / 20.0);
    }

    public double ExitDbfs { get; }

    public double EntryDbfs { get; }

    public bool IsVoiced { get; private set; }

    public bool Push(float rms)
    {
        IsVoiced = IsVoiced ? rms >= _exitRms : rms >= _entryRms;
        return IsVoiced;
    }

    public bool Resume(float rms)
    {
        IsVoiced = rms >= _exitRms;
        return IsVoiced;
    }

    public void Reset() => IsVoiced = false;
}
