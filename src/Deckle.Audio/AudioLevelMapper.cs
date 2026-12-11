namespace Deckle.Audio;

public static class AudioLevelMapper
{
    public static float EmaAlpha = 0.25f;

    public const float WindowSpanDb = 20f;

    public const float Exponent = 0.5f;

    private sealed record Window(float MinDbfs, float MaxDbfs);

    private static Window _window = null!;

    static AudioLevelMapper() => Apply(new CaptureSettings().VoiceLevelDbfs);

    public static float MinDbfs => Volatile.Read(ref _window).MinDbfs;

    public static float MaxDbfs => Volatile.Read(ref _window).MaxDbfs;

    public static void Apply(double voiceLevelDbfs)
    {
        float min = (float)voiceLevelDbfs;
        Volatile.Write(ref _window, new Window(min, min + WindowSpanDb));
    }

    public static float RmsToPerceptualLevel(float rms)
    {
        if (rms <= 0f) return 0f;
        Window w = Volatile.Read(ref _window);
        float dbfs = 20f * MathF.Log10(rms);
        float t = Math.Clamp((dbfs - w.MinDbfs) / (w.MaxDbfs - w.MinDbfs), 0f, 1f);
        return MathF.Pow(t, Exponent);
    }
}
