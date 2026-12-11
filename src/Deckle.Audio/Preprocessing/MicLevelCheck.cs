using System;

namespace Deckle.Audio;

public static class MicLevelCheck
{
    public const double RecommendDeltaDb = 6.0;

    public const double MarginalDeltaDb = 2.0;

    private const double SilenceFloorDbfs = -120.0;

    public static MicLevelAssessment Assess(float[] pcm, PreprocessingSettings settings, double voiceLevelDbfs)
    {
        if (pcm is null || pcm.Length == 0)
        {
            return NoSignal(settings, voiceLevelDbfs);
        }

        PreprocessingResult r = TranscriptionPreprocessor.Process(pcm, settings);

        if (r.InputRmsDbfs <= SilenceFloorDbfs)
        {
            return NoSignal(settings, voiceLevelDbfs);
        }

        double deficit = settings.TargetRmsDbfs - r.InputRmsDbfs;
        PreprocessingAdvice advice =
            deficit >= RecommendDeltaDb ? PreprocessingAdvice.Recommended
          : deficit >= MarginalDeltaDb ? PreprocessingAdvice.Marginal
          :                              PreprocessingAdvice.NotNeeded;

        MicFrameLevelReading frames = MicFrameLevels.Measure(pcm, voiceLevelDbfs);

        return new MicLevelAssessment(
            HasSignal:        true,
            RawRmsDbfs:       r.InputRmsDbfs,
            ProcessedRmsDbfs: r.OutputRmsDbfs,
            TargetRmsDbfs:    settings.TargetRmsDbfs,
            MakeupGainDb:     r.MakeupGainDb,
            Advice:           advice,
            VoiceMarginDb:    frames.LoudestTenthDbfs - voiceLevelDbfs,
            VoicedShare:      frames.VoicedShare);
    }

    public static MicLevelAssessment NoSignal(PreprocessingSettings settings, double voiceLevelDbfs)
        => new(
            HasSignal:        false,
            RawRmsDbfs:       SilenceFloorDbfs,
            ProcessedRmsDbfs: SilenceFloorDbfs,
            TargetRmsDbfs:    settings.TargetRmsDbfs,
            MakeupGainDb:     0.0,
            Advice:           PreprocessingAdvice.NotNeeded,
            VoiceMarginDb:    SilenceFloorDbfs - voiceLevelDbfs,
            VoicedShare:      0.0);
}

public enum PreprocessingAdvice
{
    NotNeeded,
    Marginal,
    Recommended,
}

public readonly record struct MicLevelAssessment(
    bool HasSignal,
    double RawRmsDbfs,
    double ProcessedRmsDbfs,
    double TargetRmsDbfs,
    double MakeupGainDb,
    PreprocessingAdvice Advice,
    double VoiceMarginDb,
    double VoicedShare);
