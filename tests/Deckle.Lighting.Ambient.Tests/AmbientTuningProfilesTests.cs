using System.Text.Json;
using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "unit")]
public sealed class AmbientTuningProfilesTests
{
    private static AmbientSettings Tuned()
    {
        var s = new AmbientSettings
        {
            BrightnessCurveX1 = 0.2,
            BrightnessCurveY1 = 0.1,
            BrightnessCurveX2 = 0.8,
            BrightnessCurveY2 = 0.9,
            MinBrightnessEnabled = false,
            MinBrightness = 12,
            SmoothingAlpha = 0.4,
            ChangeThreshold = 3,
            ExposureEv = -0.5,
            SaturationBoost = 1.4,
        };
        return s;
    }

    [Fact]
    public void SavingCapturesExactlyTheTuningValues()
    {
        var s = Tuned();
        s.BorderCells = 20;

        Assert.True(AmbientTuningProfiles.Save(s, "  Movie  "));

        var profile = Assert.Single(s.TuningProfiles);
        Assert.Equal("Movie", profile.Name);
        Assert.Equal(new AmbientTuning(0.2, 0.1, 0.8, 0.9, false, 12, 0.4, 3, -0.5, 1.4), profile.Tuning);
    }

    [Fact]
    public void ABlankNameSavesNothing()
    {
        var s = Tuned();

        Assert.False(AmbientTuningProfiles.Save(s, "   "));
        Assert.Empty(s.TuningProfiles);
    }

    [Fact]
    public void ApplyingSetsTheTuningAndLeavesTheRestAlone()
    {
        var source = Tuned();
        AmbientTuningProfiles.Save(source, "Movie");
        var s = new AmbientSettings { BorderCells = 20, TuningProfiles = source.TuningProfiles };

        AmbientTuningProfiles.Apply(s, s.TuningProfiles[0]);

        Assert.Equal(AmbientTuning.From(source), AmbientTuning.From(s));
        Assert.Equal(20, s.BorderCells);
    }

    [Fact]
    public void TheSelectedProfileIsTheOneMatchingTheCurrentTuning()
    {
        var s = new AmbientSettings();
        AmbientTuningProfiles.Save(s, "Default");
        s.ExposureEv = 1.0;
        AmbientTuningProfiles.Save(s, "Bright");

        Assert.Equal("Bright", AmbientTuningProfiles.Selected(s)?.Name);

        s.ExposureEv = 0.0;
        Assert.Equal("Default", AmbientTuningProfiles.Selected(s)?.Name);

        s.SaturationBoost = 1.5;
        Assert.Null(AmbientTuningProfiles.Selected(s));
    }

    [Fact]
    public void SavingUnderAUsedNameReplacesThatProfileInPlace()
    {
        var s = new AmbientSettings();
        AmbientTuningProfiles.Save(s, "Movie");
        AmbientTuningProfiles.Save(s, "Game");
        s.ExposureEv = 1.5;

        AmbientTuningProfiles.Save(s, "movie");

        Assert.Equal(2, s.TuningProfiles.Count);
        Assert.Equal(1.5, s.TuningProfiles[0].Tuning.ExposureEv);
        Assert.Equal("Game", s.TuningProfiles[1].Name);
    }

    [Fact]
    public void ADeletedProfileIsGone()
    {
        var s = new AmbientSettings();
        AmbientTuningProfiles.Save(s, "Movie");
        s.ExposureEv = 1.0;
        AmbientTuningProfiles.Save(s, "Game");

        Assert.True(AmbientTuningProfiles.Delete(s, s.TuningProfiles[0]));

        Assert.Equal("Game", Assert.Single(s.TuningProfiles).Name);
    }

    [Fact]
    public void ApplyingAsksFirstOnlyWhenAnUnsavedTuningWouldBeLost()
    {
        var s = new AmbientSettings();
        s.ExposureEv = 1.0;
        Assert.False(AmbientTuningProfiles.ApplyLosesTuning(s));

        AmbientTuningProfiles.Save(s, "Bright");
        Assert.False(AmbientTuningProfiles.ApplyLosesTuning(s));

        s.ExposureEv = 0.0;
        Assert.False(AmbientTuningProfiles.ApplyLosesTuning(s));

        s.SaturationBoost = 1.5;
        Assert.True(AmbientTuningProfiles.ApplyLosesTuning(s));
    }

    [Fact]
    public void TheSettingsFileRoundTripsTheProfiles()
    {
        var s = Tuned();
        AmbientTuningProfiles.Save(s, "Movie");

        string json = JsonSerializer.Serialize(s, AmbientSettingsService.JsonOptions);
        var loaded = JsonSerializer.Deserialize<AmbientSettings>(json, AmbientSettingsService.JsonOptions)!;

        Assert.Equal(s.TuningProfiles, loaded.TuningProfiles);
    }

    [Fact]
    public void AnOlderSettingsFileLoadsWithNoProfiles()
    {
        var loaded = JsonSerializer.Deserialize<AmbientSettings>(
            """{ "enabled": true, "exposureEv": 0.5 }""",
            AmbientSettingsService.JsonOptions)!;

        Assert.Empty(loaded.TuningProfiles);
        Assert.Equal(0.5, loaded.ExposureEv);
    }
}
