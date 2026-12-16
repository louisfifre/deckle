namespace Deckle.Lighting.Ambient;

public sealed record AmbientTuning(
    double BrightnessCurveX1,
    double BrightnessCurveY1,
    double BrightnessCurveX2,
    double BrightnessCurveY2,
    bool MinBrightnessEnabled,
    int MinBrightness,
    double SmoothingAlpha,
    int ChangeThreshold,
    double ExposureEv,
    double SaturationBoost)
{
    public static AmbientTuning From(AmbientSettings s) => new(
        s.BrightnessCurveX1,
        s.BrightnessCurveY1,
        s.BrightnessCurveX2,
        s.BrightnessCurveY2,
        s.MinBrightnessEnabled,
        s.MinBrightness,
        s.SmoothingAlpha,
        s.ChangeThreshold,
        s.ExposureEv,
        s.SaturationBoost);

    public void ApplyTo(AmbientSettings s)
    {
        s.BrightnessCurveX1    = BrightnessCurveX1;
        s.BrightnessCurveY1    = BrightnessCurveY1;
        s.BrightnessCurveX2    = BrightnessCurveX2;
        s.BrightnessCurveY2    = BrightnessCurveY2;
        s.MinBrightnessEnabled = MinBrightnessEnabled;
        s.MinBrightness        = MinBrightness;
        s.SmoothingAlpha       = SmoothingAlpha;
        s.ChangeThreshold      = ChangeThreshold;
        s.ExposureEv           = ExposureEv;
        s.SaturationBoost      = SaturationBoost;
    }
}

public sealed record AmbientTuningProfile(string Name, AmbientTuning Tuning);

public static class AmbientTuningProfiles
{
    public static bool Save(AmbientSettings s, string name)
    {
        name = name.Trim();
        if (name.Length == 0) return false;

        var profile = new AmbientTuningProfile(name, AmbientTuning.From(s));
        int index = s.TuningProfiles.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) s.TuningProfiles[index] = profile;
        else s.TuningProfiles.Add(profile);
        return true;
    }

    public static void Apply(AmbientSettings s, AmbientTuningProfile profile) => profile.Tuning.ApplyTo(s);

    public static bool Delete(AmbientSettings s, AmbientTuningProfile profile) => s.TuningProfiles.Remove(profile);

    public static AmbientTuningProfile? Selected(AmbientSettings s)
    {
        var current = AmbientTuning.From(s);
        return s.TuningProfiles.Find(p => p.Tuning == current);
    }

    public static bool ApplyLosesTuning(AmbientSettings s) =>
        s.TuningProfiles.Count > 0
        && Selected(s) is null
        && AmbientTuning.From(s) != AmbientTuning.From(new AmbientSettings());
}
