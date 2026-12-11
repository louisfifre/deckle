namespace Deckle.Audio;

public sealed class PreprocessingSettings
{
    public bool Enabled { get; set; } = false;

    public bool  HighPassEnabled { get; set; } = true;
    public float HighPassHz      { get; set; } = 90f;

    public bool  GateEnabled       { get; set; } = false;
    public float GateThresholdDbfs { get; set; } = -55f;
    public float GateRatio         { get; set; } = 2f;
    public float GateAttackMs      { get; set; } = 5f;
    public float GateReleaseMs     { get; set; } = 150f;

    public bool  CompressorEnabled { get; set; } = true;
    public float CompThresholdDbfs { get; set; } = -24f;
    public float CompRatio         { get; set; } = 2f;
    public float CompKneeDb        { get; set; } = 6f;
    public float CompAttackMs      { get; set; } = 8f;
    public float CompReleaseMs     { get; set; } = 150f;

    public float TargetRmsDbfs   { get; set; } = -20f;
    public float MaxMakeupGainDb { get; set; } = 24f;

    public bool  LimiterEnabled     { get; set; } = true;
    public float LimiterCeilingDbfs { get; set; } = -1f;
    public float LimiterReleaseMs   { get; set; } = 50f;
}
